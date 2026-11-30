using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit.Cli;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// The agent loop over the real CLI/MCP surface: every baseline move is journaled,
/// $GITHUB_STEP_SUMMARY carries the contract block, and fix previews its diff before
/// writing (MCP fix writes only on explicit apply=true).
/// </summary>
[TestClass]
public class ContractLoopTests
{
    private static readonly string SelfDll = Assembly.GetExecutingAssembly().Location;

    // WFL002 fixture (mirrors CodeFixEngineTests): AutoSize=true next to Text is fixable.
    private const string FixableSource =
        "using System.Windows.Forms;\npublic class Form1 { void M() {\n    var b = new Button { AutoSize = true, Text = \"Hello\" };\n} }\n";

    private string _dir = null!;
    private string _origDir = null!;

    [TestInitialize]
    public void Setup()
    {
        _origDir = Directory.GetCurrentDirectory();
        _dir = Path.Combine(Path.GetTempPath(), "WtfContractLoop_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        Directory.SetCurrentDirectory(_dir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        Directory.SetCurrentDirectory(_origDir);
        try { Directory.Delete(_dir, true); } catch { }
    }

    private static (int Exit, string Output) RunCaptured(params string[] args)
    {
        var origOut = Console.Out;
        var origErr = Console.Error;
        var capture = new StringWriter();
        try
        {
            Console.SetOut(capture);
            Console.SetError(capture);
            return (Program.Main(args), capture.ToString());
        }
        finally
        {
            Console.SetOut(origOut);
            Console.SetError(origErr);
        }
    }

    private static string Sha256Hex(string file) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();

    [TestMethod]
    public void BaselineEveryMoveIsJournaled_NoteOrNone()
    {
        Assert.AreEqual(0, RunCaptured("check", SelfDll, "--baseline", "bl.json").Exit, "first run captures");
        Assert.AreEqual(0, RunCaptured("check", SelfDll, "--baseline", "bl.json", "--update-baseline", "--note", "intentional redesign").Exit);

        var lines = File.ReadAllLines(Path.Combine(_dir, "baseline.log"));
        Assert.AreEqual(2, lines.Length, "create and retake are both journaled");
        var first = JsonNode.Parse(lines[0])!.AsObject();
        Assert.AreEqual("baseline-update", (string?)first["type"]);
        Assert.AreEqual("<none>", (string?)first["note"], "a note-less capture is visible as <none> in the PR diff");
        Assert.IsTrue(((string?)first["at"])!.EndsWith("Z"), "UTC timestamp");

        var second = JsonNode.Parse(lines[1])!.AsObject();
        Assert.AreEqual("intentional redesign", (string?)second["note"]);
        Assert.AreEqual(Sha256Hex(Path.Combine(_dir, "bl.json")), (string?)second["sha256"],
            "the journal pins the exact baseline bytes it accepted");
    }

    [TestMethod]
    public void Check_AppendsContractStepSummary_WhenEnvProvidesPath()
    {
        var summary = Path.Combine(_dir, "step.md");
        Environment.SetEnvironmentVariable("GITHUB_STEP_SUMMARY", summary);
        try
        {
            RunCaptured("check", SelfDll, "--form", "A11yBrokenForm");
        }
        finally
        {
            Environment.SetEnvironmentVariable("GITHUB_STEP_SUMMARY", null);
        }
        var md = File.ReadAllText(summary);
        StringAssert.Contains(md, "## wtf-desktop-ui-audit — FAIL");
        StringAssert.Contains(md, "| rule | severity | where | message |");
        using var doc = JsonDocument.Parse(md.Split("```json\n")[1].Split("\n```")[0]);
        Assert.AreEqual("1", doc.RootElement.GetProperty("contractVersion").GetString());
    }

    [TestMethod]
    public void Fix_DiffPreviewsWithoutWriting_ApplyWrites()
    {
        var file = Path.Combine(_dir, "Form1.cs");
        File.WriteAllText(file, FixableSource);

        var (exit, outDiff) = RunCaptured("fix", file, "--diff");
        Assert.AreEqual(0, exit);
        StringAssert.Contains(outDiff, "[diff] would fix");
        StringAssert.Contains(outDiff, "@@");
        StringAssert.Contains(outDiff, "-    var b = new Button { AutoSize = true");
        StringAssert.Contains(outDiff, "+    var b = new Button { Text");
        Assert.AreEqual(FixableSource, File.ReadAllText(file), "--diff must never write");

        var (exitApply, outApply) = RunCaptured("fix", file, "--apply");
        Assert.AreEqual(0, exitApply);
        StringAssert.Contains(outApply, "@@");
        Assert.IsFalse(File.ReadAllText(file).Contains("AutoSize = true"), "--apply writes the previewed fix");
    }

    [TestMethod]
    public void Fix_LegacyDryRun_AndDefaultApply_KeepBehaviour()
    {
        var preview = Path.Combine(_dir, "Preview.cs");
        File.WriteAllText(preview, FixableSource);
        var (_, outDry) = RunCaptured("fix", preview, "--dry-run");
        StringAssert.Contains(outDry, "[dry-run] would fix");
        Assert.IsFalse(outDry.Contains("@@"), "legacy preview stays text-only");
        Assert.AreEqual(FixableSource, File.ReadAllText(preview), "--dry-run must never write");

        var silent = Path.Combine(_dir, "Silent.cs");
        File.WriteAllText(silent, FixableSource);
        var (_, outPlain) = RunCaptured("fix", silent);
        StringAssert.Contains(outPlain, "fixed:");
        Assert.IsFalse(outPlain.Contains("@@"), "default apply keeps the legacy no-diff output");
        Assert.IsFalse(File.ReadAllText(silent).Contains("AutoSize = true"));
    }

    private static string McpToolCall(string tool, object arguments) =>
        McpServer.HandleLine(JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 5,
            method = "tools/call",
            @params = new { name = tool, arguments },
        }))!;

    private static string ResultText(string responseJson) =>
        JsonDocument.Parse(responseJson).RootElement.GetProperty("result")
            .GetProperty("content")[0].GetProperty("text").GetString()!;

    [TestMethod]
    public void McpFix_DiffByDefaultWritesNothing_ApplyTrueWrites()
    {
        var file = Path.Combine(_dir, "McpForm.cs");
        File.WriteAllText(file, FixableSource);

        var text = ResultText(McpToolCall("fix", new { path = file }));
        StringAssert.Contains(text, "@@");
        Assert.AreEqual(FixableSource, File.ReadAllText(file), "MCP fix is diff-only unless apply=true");

        ResultText(McpToolCall("fix", new { path = file, apply = true }));
        Assert.IsFalse(File.ReadAllText(file).Contains("AutoSize = true"));
    }

    [TestMethod]
    public void McpCheck_UpdateBaselineWithoutNote_IsRejectedAndTouchesNothing()
    {
        var bl = Path.Combine(_dir, "mcpbl.json");
        var response = JsonDocument.Parse(McpToolCall("check",
            new { dll = SelfDll, baseline = bl, updateBaseline = true }));
        StringAssert.Contains(response.RootElement.GetProperty("error").GetProperty("message").GetString()!, "note");
        Assert.IsFalse(File.Exists(bl), "a rejected re-pin must not touch the baseline");
    }

    [TestMethod]
    public void McpCheck_UpdateBaselineWithNote_ReTakesAndJournals()
    {
        var bl = Path.Combine(_dir, "mcpbl.json");
        var text = ResultText(McpToolCall("check",
            new { dll = SelfDll, baseline = bl, updateBaseline = true, note = "agent justified retake" }));
        StringAssert.Contains(text, "exit code: 0");
        Assert.IsTrue(File.Exists(bl));
        var lines = File.ReadAllLines(Path.Combine(_dir, "baseline.log"));
        Assert.AreEqual("agent justified retake", (string?)JsonNode.Parse(lines[^1])!["note"]);
    }
}
