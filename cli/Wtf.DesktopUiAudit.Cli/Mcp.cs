using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Wtf.DesktopUiAudit.Cli;

/// <summary>
/// Minimal MCP (Model Context Protocol) server over stdio: newline-delimited JSON-RPC 2.0
/// exposing the existing in-proc command handlers as tools. Tool stdout is captured and
/// returned as text content, so stdout stays reserved for protocol frames (stderr is the
/// log channel).
/// shortcut: protocol subset (initialize/ping/tools only, no resources/prompts/sampling);
/// if a client needs more, switch to the official ModelContextProtocol SDK instead of
/// extending this by hand.
/// </summary>
internal static class McpServer
{
    const string ProtocolFallback = "2025-03-26";
    static readonly string[] SupportedProtocols = { "2024-11-05", "2025-03-26", "2025-06-18" };

    /// <summary>Reads request lines from stdin and writes responses to stdout until EOF.</summary>
    public static void RunStdio()
    {
        string? line;
        while ((line = Console.ReadLine()) != null)
        {
            if (string.IsNullOrWhiteSpace(line)) continue;
            var response = HandleLine(line);
            if (response != null)
            {
                Console.WriteLine(response);
                Console.Out.Flush();
            }
        }
    }

    /// <summary>Handles one request line and returns the response, or null for notifications. Never throws.</summary>
    public static string? HandleLine(string line)
    {
        JsonElement id;
        var hasId = false;
        string method;
        JsonElement request = default;
        try
        {
            using var probe = JsonDocument.Parse(line);
            var root = probe.RootElement;
            if (root.ValueKind != JsonValueKind.Object
                || !root.TryGetProperty("method", out var m) || m.ValueKind != JsonValueKind.String)
                return Error(null, -32600, "Invalid Request");
            method = m.GetString()!;
            hasId = root.TryGetProperty("id", out id);
            if (!hasId) return null; // notification: initialized, cancelled, ...
            request = root.Clone();
        }
        catch (JsonException)
        {
            return Error(null, -32700, "Parse error");
        }

        try
        {
            return method switch
            {
                "initialize" => Result(request.GetProperty("id"), InitializeResult(request)),
                "ping" => Result(request.GetProperty("id"), new { }),
                "tools/list" => Result(request.GetProperty("id"), new { tools = Tools }),
                "tools/call" => Result(request.GetProperty("id"), CallTool(request)),
                _ => Error(request.GetProperty("id"), -32601, $"'{method}' not found"),
            };
        }
        catch (Exception ex)
        {
            return Error(request.GetProperty("id"), -32603, ex.Message);
        }
    }

    static object InitializeResult(JsonElement root)
    {
        var requested =
            root.TryGetProperty("params", out var p)
            && p.TryGetProperty("protocolVersion", out var pv) && pv.ValueKind == JsonValueKind.String
                ? pv.GetString()
                : null;
        return new
        {
            protocolVersion = requested is not null && SupportedProtocols.Contains(requested) ? requested : ProtocolFallback,
            capabilities = new { tools = new { } },
            serverInfo = new
            {
                name = "wtf-desktop-ui-audit",
                version = typeof(McpServer).Assembly.GetName().Version?.ToString(3) ?? "1.2.0",
            },
        };
    }

    static readonly object[] Tools =
    {
        new
        {
            name = "check",
            description = "Check a compiled WinForms assembly headlessly for layout, accessibility, " +
                          "UX and performance issues. Returns the report text and the exit code " +
                          "(0 = clean or gate passed, 1 = issues found or usage error).",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    dll = new { type = "string", description = "Path to the target assembly (.dll)" },
                    format = new { type = "string", description = "Report format: summary (default, compact per-rule), console, json" },
                    profile = new { type = "string", description = "strict | relaxed | a11y | performance | layout-only | ux" },
                    failOn = new { type = "string", description = "any | warning | error (default: any)" },
                    forms = new { type = "string", description = "Comma-separated Form type names to scope the check to" },
                    dpi = new { type = "string", description = "Comma-separated DPIs to render as variants, e.g. 96,120" },
                    screenshotDir = new { type = "string", description = "Write a PNG per form into this directory for visual review" },
                },
                required = new[] { "dll" },
            },
        },
        new
        {
            name = "check_wpf",
            description = "Check a WPF XAML file (Window or framework element) headlessly for layout, " +
                          "accessibility and WPF rules. x:Class and event-handler attributes are stripped " +
                          "automatically, so real app markup parses without code-behind. Returns the report " +
                          "text and the exit code (0 = clean, 1 = issues found or usage error).",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    xaml = new { type = "string", description = "Path to the .xaml file" },
                    format = new { type = "string", description = "Report format: summary (default, compact per-rule), console, json" },
                    excludeRules = new { type = "string", description = "Comma-separated rule IDs to skip" },
                    noTabExpansion = new { type = "boolean", description = "Check only the active tab; do not switch TabItems (their SelectionChanged handlers run during a normal check)" },
                },
                required = new[] { "xaml" },
            },
        },
        new
        {
            name = "fix",
            description = "Apply mechanical WFL001-WFL005 source fixes via Roslyn. dryRun defaults to " +
                          "true: show the human the diff before passing dryRun=false explicitly.",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    path = new { type = "string", description = "A .cs file or a directory to scan" },
                    dryRun = new { type = "boolean", description = "Preview only (default: true)" },
                },
                required = new[] { "path" },
            },
        },
        new
        {
            name = "diff",
            description = "Compare two saved check reports (JSON or SARIF). Exit 1 when issues were added " +
                          "versus the baseline.",
            inputSchema = new
            {
                type = "object",
                properties = new
                {
                    before = new { type = "string", description = "Baseline report path" },
                    after = new { type = "string", description = "Current report path" },
                },
                required = new[] { "before", "after" },
            },
        },
        new
        {
            name = "rules",
            description = "List every rule with its ID, severity and one-line prescription.",
            inputSchema = new { type = "object", properties = new { } },
        },
        new
        {
            name = "doctor",
            description = "Environment diagnostics: version, config presence, baselines.",
            inputSchema = new { type = "object", properties = new { } },
        },
    };

    static object CallTool(JsonElement root)
    {
        var @params = root.GetProperty("params");
        var name = @params.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? n.GetString() : null;
        var args = @params.TryGetProperty("arguments", out var a) ? a : default;

        string[]? argv = name switch
        {
            "check" => CheckArgs(args),
            "check_wpf" => WpfArgs(args),
            "fix" => new[] { StrRequired(args, "path") }
                .Concat(args.ValueKind == JsonValueKind.Object
                        && args.TryGetProperty("dryRun", out var dr) && dr.ValueKind == JsonValueKind.True
                        ? new[] { "--dry-run" } : Array.Empty<string>()).ToArray(),
            "diff" => new[] { StrRequired(args, "before"), StrRequired(args, "after") },
            "rules" => Array.Empty<string>(),
            "doctor" => Array.Empty<string>(),
            _ => null,
        };

        if (argv is null)
            return Text($"Unknown tool: {name}", isError: true);

        var (output, exit) = RunCaptured(name!, argv);
        return Text($"{output}\nexit code: {exit}", isError: false);
    }

    /// <summary>Runs a command handler with stdout and stderr captured so protocol frames stay intact.</summary>
    static (string Output, int Exit) RunCaptured(string tool, string[] argv)
    {
        var origOut = Console.Out;
        var origErr = Console.Error;
        // One writer for both streams: handlers report failures on stderr, and dropping it
        // made a check that could not load its input reach the client as empty output.
        var capture = new StringWriter();
        Console.SetOut(capture);
        Console.SetError(capture);
        try
        {
            var exit = tool switch
            {
                "check" => Program.CmdCheck(argv),
                "check_wpf" => Program.CmdCheckWpf(argv),
                "fix" => Program.CmdFix(argv),
                "diff" => Program.CmdDiff(argv),
                "rules" => Program.CmdRules(),
                _ => Program.CmdDoctor(),
            };
            return (capture.ToString(), exit);
        }
        finally
        {
            Console.SetOut(origOut);
            Console.SetError(origErr);
        }
    }

    static string[] CheckArgs(JsonElement a)
    {
        // Default to summary: agents get a dozen lines instead of hundreds of context.
        var format = a.ValueKind == JsonValueKind.Object
            && a.TryGetProperty("format", out var f) && f.ValueKind == JsonValueKind.String
            ? f.GetString()! : "summary";
        var argv = new List<string> { StrRequired(a, "dll"), "--format", format };
        Opt(argv, a, "profile", "--profile");
        Opt(argv, a, "failOn", "--fail-on");
        Opt(argv, a, "forms", "--form");
        Opt(argv, a, "dpi", "--dpi");
        Opt(argv, a, "screenshotDir", "--screenshot");
        return argv.ToArray();
    }

    static string[] WpfArgs(JsonElement a)
    {
        var format = a.ValueKind == JsonValueKind.Object
            && a.TryGetProperty("format", out var f) && f.ValueKind == JsonValueKind.String
            ? f.GetString()! : "summary";
        var argv = new List<string> { StrRequired(a, "xaml"), "--format", format };
        Opt(argv, a, "excludeRules", "--exclude-rules");
        if (a.ValueKind == JsonValueKind.Object && a.TryGetProperty("noTabExpansion", out var nt) && nt.ValueKind == JsonValueKind.True)
            argv.Add("--no-tab-expansion");
        return argv.ToArray();
    }

    static string StrRequired(JsonElement a, string prop) =>
        a.ValueKind == JsonValueKind.Object && a.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString()!
            : throw new ArgumentException($"missing required string argument: {prop}");

    static void Opt(List<string> argv, JsonElement a, string prop, string flag)
    {
        if (a.ValueKind == JsonValueKind.Object && a.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String)
        {
            argv.Add(flag);
            argv.Add(v.GetString()!);
        }
    }

    static object Text(string text, bool isError) =>
        new { content = new[] { new { type = "text", text } }, isError };

    static string Result(JsonElement id, object payload) =>
        JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result = payload });

    static string Error(JsonElement? id, int code, string message) =>
        JsonSerializer.Serialize(new { jsonrpc = "2.0", id, error = new { code, message } });
}

/// <summary>
/// <c>init --mcp</c>: registers the MCP server in the <c>.mcp.json</c> project config
/// (Claude Code standard; merge preserves unrelated keys) and prints the command for
/// harnesses with other config formats (OpenCode, Hermes).
/// </summary>
internal static class McpConfig
{
    public static int Install(string root)
    {
        var exe = Environment.ProcessPath ?? "wtf-desktop-ui-audit";
        var path = Path.Combine(root, ".mcp.json");
        var node = File.Exists(path) ? JsonNode.Parse(File.ReadAllText(path)) ?? new JsonObject() : new JsonObject();
        if (node["mcpServers"] is not JsonObject servers)
        {
            servers = new JsonObject();
            node["mcpServers"] = servers;
        }
        servers["wtf-desktop-ui-audit"] = new JsonObject { ["command"] = exe, ["args"] = new JsonArray("mcp") };
        File.WriteAllText(path, node.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"MCP server config written: {path}");
        Console.WriteLine($"For other harnesses register the command manually (OpenCode: https://opencode.ai/docs/mcp-servers, Hermes):");
        Console.WriteLine($"  \"{exe}\" mcp");
        return 0;
    }
}
