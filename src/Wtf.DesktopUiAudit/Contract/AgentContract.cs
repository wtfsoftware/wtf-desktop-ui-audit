using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Wtf.DesktopUiAudit.CodeFix;
using Wtf.DesktopUiAudit.Reporters;

namespace Wtf.DesktopUiAudit.Contract;

/// <summary>
/// agent-contract v1 envelope (contract/agent-contract-v1.schema.json, vendored from
/// wtfsoftware/wtf-web-ui-audit). An additive section of report.json and of every MCP
/// result, so one agent loop reads one normalized finding shape across both gates.
/// Tool-native fields stay untouched next to it.
/// </summary>
public static class AgentContract
{
    /// <summary>Key normalization shared with the web sibling: mask digit runs of 4+
    /// (ports/timings churn across machines; 3-digit HTTP statuses stay distinct).</summary>
    private static readonly Regex DigitRuns = new(@"\d{4,}", RegexOptions.Compiled);

    public static string Stabilize(string message) => DigitRuns.Replace(message, "#");

    /// <summary>Stable identity of one finding: sha256(rule|locIdentity|stabilized message),
    /// lowercase hex. Same finding -> same key in any later run, so the loop tells
    /// "still broken" from "newly broken".</summary>
    public static string FindingKey(string rule, string locIdentity, string message)
        => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{rule}|{locIdentity}|{Stabilize(message)}"))).ToLowerInvariant();

    /// <summary>
    /// Key -> tree path ("MainForm/panelOk/btnOk") for every control row. The walker stores
    /// Name as a unique key (type name when unnamed, "#N" on collision) and ParentName as the
    /// parent's key; the root container (form) is not itself a row, so its key starts the path.
    /// First occurrence wins: a merged multi-form snapshot may repeat a key, first form kept.
    /// </summary>
    public static Dictionary<string, string> ControlPaths(IReadOnlyList<ControlRect> controls)
    {
        var path = new Dictionary<string, string>();
        foreach (var c in controls)
        {
            if (path.ContainsKey(c.Name)) continue;
            path[c.Name] = string.IsNullOrEmpty(c.ParentName)
                ? c.Name
                : (path.TryGetValue(c.ParentName, out var parent) ? parent : c.ParentName) + "/" + c.Name;
        }
        return path;
    }

    /// <summary>Builds the contract block for a finished check. outcome is the run verdict
    /// ("pass"/"fail"); baselinePath is set only when the run was gated against a ratchet
    /// baseline, which is what makes the re-pin escape hatch worth suggesting.</summary>
    public static JsonObject Build(LayoutReport report, string outcome, string? baselinePath = null)
    {
        var paths = ControlPaths(report.Controls);
        var fixers = new HashSet<string>(CodeFixEngine.FixableRuleIds, StringComparer.Ordinal);
        var items = new List<(string Rule, string Severity, string Message, JsonObject Loc, string Identity, bool Fixable, string Action)>();

        foreach (var i in report.Issues)
        {
            var loc = new JsonObject();
            string identity;
            if (i.FilePath is { Length: > 0 }) // static analysis finding: file (+line, +control when emitted)
            {
                loc["file"] = i.FilePath;
                if (i.Line is int line && line > 0) loc["line"] = line;
                if (i.ControlName is { Length: > 0 }) loc["control"] = i.ControlName;
                identity = i.FilePath + "|" + (i.ControlName ?? "");
            }
            else // runtime finding: control-tree path
            {
                var control = i.ControlName is { Length: > 0 } n && paths.TryGetValue(n, out var p) ? p : i.ControlName ?? "";
                loc["control"] = control;
                identity = control;
            }
            items.Add((i.RuleId,
                i.Severity switch { Severity.Error => "error", Severity.Warning => "warn", _ => "info" },
                i.Detail, loc, identity,
                fixers.Contains(i.RuleId),
                fixers.Contains(i.RuleId) ? "apply-fix" : "manual"));
        }

        var next = new JsonArray();
        var applyFiles = items.Where(x => x.Action == "apply-fix" && x.Loc["file"] is not null)
            .Select(x => (string)x.Loc["file"]!)
            .Distinct().OrderBy(f => f, StringComparer.Ordinal).ToList();
        if (applyFiles.Count > 0)
            foreach (var file in applyFiles)
                next.Add(new JsonObject { ["action"] = "apply-fix", ["command"] = $"wtf-desktop-ui-audit fix --diff {file}" });
        else if (items.Any(x => x.Action == "apply-fix"))
            next.Add(new JsonObject { ["action"] = "apply-fix", ["command"] = "wtf-desktop-ui-audit fix --diff <file-or-dir>" });
        if (items.Any(x => x.Action == "manual"))
            next.Add(new JsonObject { ["action"] = "manual", ["command"] = null });
        if (baselinePath is { Length: > 0 })
            next.Add(new JsonObject { ["action"] = "re-pin", ["command"] = $"wtf-desktop-ui-audit check <app.dll> --baseline {baselinePath} --update-baseline --note \"<why this baseline change is intentional>\"" });

        return new JsonObject
        {
            ["contractVersion"] = "1",
            ["tool"] = ToolInfo.Name,
            ["toolVersion"] = ToolInfo.Version,
            ["outcome"] = outcome,
            ["counts"] = new JsonObject
            {
                ["error"] = items.Count(x => x.Severity == "error"),
                ["warn"] = items.Count(x => x.Severity == "warn"),
                ["fixable"] = items.Count(x => x.Fixable),
            },
            ["findings"] = new JsonArray(items.Select(x => (JsonNode)new JsonObject
            {
                ["key"] = FindingKey(x.Rule, x.Identity, x.Message),
                ["rule"] = x.Rule,
                ["severity"] = x.Severity,
                ["message"] = x.Message,
                ["helpUrl"] = null,
                ["loc"] = x.Loc,
                ["fixable"] = x.Fixable,
                ["fixId"] = x.Fixable ? x.Rule : null,
                ["action"] = x.Action,
            }).ToArray()),
            ["nextActions"] = next,
        };
    }

    /// <summary>
    /// GitHub Actions job summary (mirrors the web sibling): a human-readable table plus the
    /// compact contract block in fenced json, so the agent triages straight off the run page
    /// while report.json stays the full machine source. The table caps; the note says so.
    /// </summary>
    public static string StepSummary(JsonObject contract, int cap = 50)
    {
        static string Esc(string s) => s.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
        var findings = contract["findings"]!.AsArray();
        var counts = contract["counts"]!.AsObject();
        var lines = new List<string>
        {
            $"## {ToolInfo.Name} — {((string)contract["outcome"]!).ToUpperInvariant()}",
            "",
            $"findings={findings.Count} error={(int)counts["error"]!} warn={(int)counts["warn"]!} fixable={(int)counts["fixable"]!}",
            "",
        };
        if (findings.Count > 0)
        {
            lines.Add("| rule | severity | where | message |");
            lines.Add("| --- | --- | --- | --- |");
            foreach (var f in findings.Take(cap))
            {
                var loc = f!["loc"]!.AsObject();
                var where = (string?)loc["file"] ?? (string?)loc["control"] ?? "";
                lines.Add($"| {(string)f["rule"]!} | {(string)f["severity"]!} | {Esc(where)} | {Esc((string)f["message"]!)} |");
            }
            if (findings.Count > cap) { lines.Add(""); lines.Add($"_table capped at {cap} of {findings.Count}; full list in report.json_"); }
            lines.Add("");
        }
        lines.Add("```json");
        lines.Add(contract.ToJsonString());
        lines.Add("```");
        lines.Add("");
        return string.Join("\n", lines);
    }
}
