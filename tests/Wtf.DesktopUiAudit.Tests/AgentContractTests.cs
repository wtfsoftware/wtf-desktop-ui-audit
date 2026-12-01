#nullable disable
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Json.Schema;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit.Contract;
using Wtf.DesktopUiAudit.Reporters;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// agent-contract v1 conformance: vendored schema/examples are sha-pinned to the web
/// canon, every contract this tool builds validates against the vendored schema, and
/// finding keys match the web implementation byte for byte (shared vector below).
/// </summary>
[TestClass]
public class AgentContractTests
{
    // Pins against wtfsoftware/wtf-web-ui-audit@contract (files copied verbatim).
    private const string SchemaSha = "6c9f4541795113a3374d7fa5625692823eae5052991e88835bc8575cc76c47de";
    private const string WebExampleSha = "346f91f709a9d0e97b8832db77018317079084c80a7b8dfdc1c31db229fb2fd2";
    private const string DesktopExampleSha = "f73d3420bd11865f02aeade4b70532318810a99a814e697a5c14e1d0642c62fe";

    // Cross-implementation vector: the same triple is pinned in web tests/lib.test.mjs.
    // sha256("L001|MainForm/panelOk/btnOk|" + message with port masked) — one sha256, two languages.
    private const string VectorRule = "L001";
    private const string VectorLoc = "MainForm/panelOk/btnOk";
    private const string VectorMessage = "failed to load resource on port 8080 with status 404";
    private const string VectorKey = "b3820ddc4e2f427287da9b9305ac38d02a2d8fe24641350446c64201069e4c98";

    private static string ContractPath(string relative)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "contract", "agent-contract-v1.schema.json")))
            dir = dir.Parent;
        Assert.IsNotNull(dir, "vendored contract/ not found walking up from the test assembly");
        return Path.Combine(dir.FullName, "contract", relative);
    }

    private static string Sha256Hex(string file) =>
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();

    // JsonSchema.Net forbids re-registering a $id, so the vendored schema is built once per process.
    private static readonly Lazy<JsonSchema> Schema = new(() =>
        JsonSchema.FromText(File.ReadAllText(ContractPath("agent-contract-v1.schema.json"))));

    private static void AssertValidContract(string contractJson)
    {
        using var doc = JsonDocument.Parse(contractJson);
        var result = Schema.Value.Evaluate(doc.RootElement.Clone(), new EvaluationOptions { OutputFormat = OutputFormat.List });
        Assert.IsTrue(result.IsValid, JsonSerializer.Serialize(result.Details));
    }

    [TestMethod]
    public void VendoredSchema_MatchesWebCanonSha256()
        => Assert.AreEqual(SchemaSha, Sha256Hex(ContractPath("agent-contract-v1.schema.json")));

    [TestMethod]
    public void VendoredExamples_Sha256Pinned()
    {
        Assert.AreEqual(WebExampleSha, Sha256Hex(ContractPath("examples/web-contract-example.json")));
        Assert.AreEqual(DesktopExampleSha, Sha256Hex(ContractPath("examples/desktop-contract-example.json")));
    }

    [TestMethod]
    public void Examples_ConformToVendoredSchema()
    {
        AssertValidContract(File.ReadAllText(ContractPath("examples/web-contract-example.json")));
        AssertValidContract(File.ReadAllText(ContractPath("examples/desktop-contract-example.json")));
    }

    [TestMethod]
    public void FindingKey_MatchesWebImplementationVector()
        => Assert.AreEqual(VectorKey, AgentContract.FindingKey(VectorRule, VectorLoc, VectorMessage));

    [TestMethod]
    public void FindingKey_MasksLongDigitRuns_KeepsHttpStatuses()
    {
        var a = AgentContract.FindingKey("net/x", "u", "connection to port 8123 refused, status 502");
        var b = AgentContract.FindingKey("net/x", "u", "connection to port 9044 refused, status 502");
        var c = AgentContract.FindingKey("net/x", "u", "connection to port 8123 refused, status 503");
        Assert.AreEqual(a, b, "4+ digit runs are machine noise and must not fork the key");
        Assert.AreNotEqual(a, c, "3-digit statuses stay distinct");
    }

    private static LayoutReport FixtureReport() => new(
        new[]
        {
            LayoutIssue.CreateForSource("WFL003", "DockConflict", Severity.Error,
                "src/Forms/Main.Designer.cs", 42, controlName: "btnOk",
                detail: "btnOk sets Dock=Top after panelOk (already Dock=Fill) is docked first; the panel will be hidden"),
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, controlName: "btnOk",
                detail: "btnOk overlaps lblTitle by 32px (area 10240)"),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning, controlName: "panelOk",
                detail: "gap of 240px below the last control before the form bottom edge"),
        },
        new[]
        {
            Rect("MainForm", "Form", null, 0),
            Rect("panelOk", "Panel", "MainForm", 1),
            Rect("btnOk", "Button", "panelOk", 2),
            Rect("lblTitle", "Label", "MainForm", 1),
        });

    private static ControlRect Rect(string name, string type, string parent, int depth) => new(
        name, type, new System.Drawing.Rectangle(0, 0, 10, 10), new System.Drawing.Point(0, 0),
        new System.Drawing.Size(10, 10), DockStyle.None, AnchorStyles.Top, false,
        new System.Windows.Forms.Padding(), 0, 0, 0, 0, true, true, parent, null, depth);

    [TestMethod]
    public void Build_MatchesVendoredDesktopExampleExactly()
    {
        var json = AgentContract.Build(FixtureReport(), "fail", ".layoutguard/baseline.json").ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        AssertValidContract(json);
        var built = JsonNode.Parse(json)!.AsObject();
        var example = JsonNode.Parse(File.ReadAllText(ContractPath("examples/desktop-contract-example.json")))!.AsObject();
        // toolVersion comes from the running assembly, everything else is the pinned example.
        example["toolVersion"] = built["toolVersion"]?.DeepClone();
        Assert.AreEqual(example.ToJsonString(), built.ToJsonString());
    }

    [TestMethod]
    public void Build_IsDeterministic_AcrossTwoCalls()
    {
        var keys = new Func<List<string>>(() => AgentContract.Build(FixtureReport(), "fail")["findings"]
            .AsArray().Select(f => (string)f["key"]).OrderBy(k => k, StringComparer.Ordinal).ToList());
        CollectionAssert.AreEqual(keys(), keys());
        Assert.IsTrue(keys().All(k => k.Length == 64 && k.All(c => Uri.IsHexDigit(c))), "keys are 64-char lowercase hex");
    }

    [TestMethod]
    public void Build_SetsLocIdentityFixabilityAndCounts()
    {
        var contract = AgentContract.Build(FixtureReport(), "fail");
        var findings = contract["findings"].AsArray();
        var wfl = findings[0].AsObject();
        Assert.AreEqual(AgentContract.FindingKey("WFL003", "src/Forms/Main.Designer.cs|btnOk",
            "btnOk sets Dock=Top after panelOk (already Dock=Fill) is docked first; the panel will be hidden"), (string)wfl["key"]);
        Assert.AreEqual("src/Forms/Main.Designer.cs", (string)wfl["loc"]["file"]);
        Assert.AreEqual(42, (int)wfl["loc"]["line"]);
        Assert.IsTrue((bool)wfl["fixable"]);
        Assert.AreEqual("WFL003", (string)wfl["fixId"]);
        Assert.AreEqual("apply-fix", (string)wfl["action"]);

        var l001 = findings[1].AsObject();
        Assert.AreEqual("MainForm/panelOk/btnOk", (string)l001["loc"]["control"], "runtime findings carry the control-tree path");
        Assert.AreEqual("manual", (string)l001["action"]);
        Assert.IsFalse((bool)l001["fixable"]);
        Assert.IsTrue(l001.AsObject().ContainsKey("fixId"), "fixId key present");
        Assert.IsTrue(l001.ToJsonString().Contains("\"fixId\":null"), "fixId is explicit JSON null, not a dropped key");

        var counts = contract["counts"].AsObject();
        Assert.AreEqual(2, (int)counts["error"]);
        Assert.AreEqual(1, (int)counts["warn"]);
        Assert.AreEqual(1, (int)counts["fixable"]);
    }

    [TestMethod]
    public void Build_NextActions_FixFilesManualAndRepinOnlyWithBaseline()
    {
        var withBaseline = AgentContract.Build(FixtureReport(), "fail", ".layoutguard/baseline.json")["nextActions"].AsArray();
        Assert.AreEqual("apply-fix", (string)withBaseline[0]["action"]);
        Assert.AreEqual("wtf-desktop-ui-audit fix --diff src/Forms/Main.Designer.cs", (string)withBaseline[0]["command"]);
        Assert.AreEqual("manual", (string)withBaseline[1]["action"]);
        Assert.IsTrue(withBaseline[1].AsObject().ContainsKey("command"), "command key present even when null (schema requires it)");
        Assert.AreEqual("re-pin", (string)withBaseline[2]["action"]);
        Assert.IsTrue(((string)withBaseline[2]["command"]).Contains("--update-baseline --note"));

        var without = AgentContract.Build(FixtureReport(), "fail")["nextActions"].AsArray();
        Assert.AreEqual(2, without.Count);
        Assert.IsFalse(without.Any(a => (string)a["action"] == "re-pin"), "no re-pin hatch when no ratchet baseline was used");
    }

    [TestMethod]
    public void ControlPaths_BuildsRootedPaths_AndKeepsWalkerCollisionKeys()
    {
        var controls = new[]
        {
            Rect("Form1", "Form", null, 0),
            Rect("panelA", "Panel", "Form1", 1),
            Rect("Button#2", "Button", "panelA", 2), // unnamed controls arrive with the walker's collision key
        };
        var paths = AgentContract.ControlPaths(controls);
        Assert.AreEqual("Form1", paths["Form1"]);
        Assert.AreEqual("Form1/panelA", paths["panelA"]);
        Assert.AreEqual("Form1/panelA/Button#2", paths["Button#2"]);
    }

    [TestMethod]
    public void JsonReporter_EmbedsContract_AndParseIgnoresIt()
    {
        var json = JsonReporter.Serialize(FixtureReport(), "MainForm");
        AssertValidContract(JsonNode.Parse(json)!["contract"]!.ToJsonString());
        var parsed = JsonReporter.Parse(json);
        Assert.AreEqual(3, parsed.TotalCount, "baseline diffing still round-trips issues");
    }

    // ---- mutation killers: branch boundaries and StepSummary pins ----

    private static ControlRect[] Tree() =>
    [
        Rect("MainForm", "Form", null, 0),
        Rect("panelOk", "Panel", "MainForm", 1),
        Rect("btnOk", "Button", "panelOk", 2),
    ];

    private static LayoutReport Report(params LayoutIssue[] issues) => new(issues, Tree());

    [TestMethod]
    public void ControlPaths_FirstOccurrenceWins_OnMergedDuplicateKey()
    {
        var paths = AgentContract.ControlPaths(
        [
            Rect("btnOk", "Button", "panelOk", 2),
            Rect("btnOk", "Button", "otherPanel", 2), // merged multi-form snapshot repeats the key
        ]);
        Assert.AreEqual("panelOk/btnOk", paths["btnOk"], "first form must win");
    }

    [TestMethod]
    public void Build_StaticBranchBoundaries_EmptyFileIsRuntime_LineAndControlOnlyWhenPositive()
    {
        var c = AgentContract.Build(Report(
            LayoutIssue.CreateForSource("WFL003", "DockConflict", Severity.Warning, "", 3, detail: "empty file path"),
            LayoutIssue.CreateForSource("WFL003", "DockConflict", Severity.Warning, "a.cs", 0, detail: "line 0 is noise"),
            LayoutIssue.CreateForSource("WFL003", "DockConflict", Severity.Warning, "b.cs", null, controlName: "", detail: "blank control")), "fail");
        var f = c["findings"]!.AsArray();
        Assert.IsFalse(f[0]!["loc"]!.AsObject().ContainsKey("file"), "FilePath=\"\" is the runtime branch");
        Assert.AreEqual("", (string)f[0]!["loc"]!["control"]);
        Assert.AreEqual("a.cs", (string)f[1]!["loc"]!["file"]);
        Assert.IsFalse(f[1]!["loc"]!.AsObject().ContainsKey("line"), "line 0 is not a real position");
        Assert.AreEqual(AgentContract.FindingKey("WFL003", "a.cs|", "line 0 is noise"), (string)f[1]!["key"]);
        Assert.AreEqual("b.cs", (string)f[2]!["loc"]!["file"]);
        Assert.IsFalse(f[2]!["loc"]!.AsObject().ContainsKey("control"), "blank ControlName is omitted");
        Assert.AreEqual(AgentContract.FindingKey("WFL003", "b.cs|", "blank control"), (string)f[2]!["key"], "identity uses the empty control, not the blank string twice");
    }

    [TestMethod]
    public void Build_RuntimeBranch_NullControlKeyedEmpty_UnknownControlKeyedByItself()
    {
        var c = AgentContract.Build(Report(
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, controlName: null, detail: "form level"),
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, controlName: "ghost", detail: "detached control")), "fail");
        var f = c["findings"]!.AsArray();
        Assert.AreEqual("", (string)f[0]["loc"]!["control"]!, "null control keys as empty string, not a sentinel");
        Assert.AreEqual(AgentContract.FindingKey("L001", "", "form level"), (string)f[0]["key"]);
        Assert.AreEqual("ghost", (string)f[1]["loc"]!["control"], "a control missing from the tree keeps its raw name");
        Assert.AreEqual(AgentContract.FindingKey("L001", "ghost", "detached control"), (string)f[1]["key"]);
    }

    [TestMethod]
    public void Build_Severities_MapToErrorWarnInfo()
    {
        var f = AgentContract.Build(Report(
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, controlName: "btnOk", detail: "e"),
            LayoutIssue.Create("L002", "NoClipping", Severity.Warning, controlName: "btnOk", detail: "w"),
            LayoutIssue.Create("L003", "NoGaps", Severity.Info, controlName: "btnOk", detail: "i")), "fail")["findings"]!.AsArray();
        Assert.AreEqual("error", (string)f[0]["severity"]);
        Assert.AreEqual("warn", (string)f[1]["severity"]);
        Assert.AreEqual("info", (string)f[2]["severity"]);
    }

    [TestMethod]
    public void Build_NextActions_FixFilesSortedDistinct_ManualOnce_EmptyBaselineNoHatch()
    {
        var next = AgentContract.Build(Report(
            LayoutIssue.CreateForSource("WFL001", "UnparentedWidth", Severity.Error, "z.cs", 1, detail: "z file"),
            LayoutIssue.CreateForSource("WFL002", "AutoSizeConflict", Severity.Error, "a.cs", 2, detail: "a file"),
            LayoutIssue.CreateForSource("WFL003", "DockConflict", Severity.Error, "a.cs", 3, detail: "same a file again"),
            LayoutIssue.CreateForSource("A11y001", "LowContrast", Severity.Error, "manual.cs", 4, detail: "not fixable")), "pass")["nextActions"]!.AsArray();
        Assert.AreEqual(3, next.Count, "one entry per fixable file + one manual; unfixable files never get fix commands");
        Assert.AreEqual("apply-fix", (string)next[0]!["action"]);
        Assert.AreEqual("wtf-desktop-ui-audit fix --diff a.cs", (string)next[0]!["command"], "files sorted Ordinal, distinct");
        Assert.AreEqual("wtf-desktop-ui-audit fix --diff z.cs", (string)next[1]!["command"]);
        Assert.AreEqual("manual", (string)next[2]!["action"]);
        Assert.IsFalse(AgentContract.Build(Report(LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, controlName: "btnOk", detail: "x")), "fail", "")["nextActions"]!
            .AsArray().Any(a => (string)a!["action"] == "re-pin"), "baselinePath=\"\" is not a baseline");
    }

    [TestMethod]
    public void Build_NextActions_FixableOnlyAndManualOnly_ExcludeEachOther()
    {
        var fixOnly = AgentContract.Build(Report(
            LayoutIssue.Create("WFL001", "UnparentedWidth", Severity.Error, controlName: "btnOk", detail: "fixable at runtime, no file")), "fail")["nextActions"]!.AsArray();
        Assert.AreEqual(1, fixOnly.Count, "runtime fixable finding has no file → the generic fix hint only");
        Assert.AreEqual("wtf-desktop-ui-audit fix --diff <file-or-dir>", (string)fixOnly[0]!["command"]);

        var manualOnly = AgentContract.Build(Report(
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, controlName: "btnOk", detail: "x")), "fail")["nextActions"]!.AsArray();
        Assert.AreEqual(1, manualOnly.Count, "manual report must carry no apply-fix entry");
        Assert.AreEqual("manual", (string)manualOnly[0]!["action"]);
    }

    [TestMethod]
    public void Build_NextActions_FixableMixedWithManual_KeepsPlaceholderActionAndCommand()
    {
        var next = AgentContract.Build(Report(
            LayoutIssue.Create("WFL001", "UnparentedWidth", Severity.Error, controlName: "btnOk", detail: "fixable, no file"),
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, controlName: "btnOk", detail: "manual next to it")), "fail")["nextActions"]!.AsArray();
        Assert.AreEqual(2, next.Count, "Any() semantics: one fixable among manual items must still offer the generic hint");
        Assert.AreEqual("apply-fix", (string)next[0]!["action"]);
        Assert.AreEqual("wtf-desktop-ui-audit fix --diff <file-or-dir>", (string)next[0]!["command"]);
        Assert.AreEqual("manual", (string)next[1]!["action"]);
    }

    [TestMethod]
    public void StepSummary_ZeroFindings_NoTableButJsonFenceAndPassHeader()
    {
        var c = AgentContract.Build(new LayoutReport([], []), "pass");
        var text = AgentContract.StepSummary(c);
        Assert.AreEqual(0, text.Split('\n').Count(l => l.StartsWith("|")), "an empty report renders no table at all");
        StringAssert.StartsWith(text, "## wtf-desktop-ui-audit — PASS");
        StringAssert.Contains(text, "findings=0 error=0 warn=0 fixable=0");
        StringAssert.Contains(text, "```json\n" + c.ToJsonString() + "\n```\n");
        var lines = text.Split('\n');
        Assert.AreEqual("", lines[1], "blank line under the header");
        Assert.AreEqual("", lines[3], "blank line under the counts line");
        Assert.AreEqual("```json", lines[4], "no findings means no table: the fence follows the blanks directly");
        Assert.AreEqual("```", lines[6]);
        Assert.AreEqual("", lines[^1], "the summary ends with a blank line for markdown");
    }

    [TestMethod]
    public void StepSummary_LocWithoutFileOrControl_RendersEmptyWhereCell()
    {
        var contract = new JsonObject
        {
            ["outcome"] = "fail",
            ["counts"] = new JsonObject { ["error"] = 1, ["warn"] = 0, ["fixable"] = 0 },
            ["findings"] = new JsonArray(new JsonObject
            {
                ["rule"] = "R", ["severity"] = "error", ["message"] = "m", ["loc"] = new JsonObject(),
            }),
        };
        var lines = AgentContract.StepSummary(contract).Split('\n');
        Assert.AreEqual("| R | error |  | m |", lines[6], "empty where cell, not a placeholder string");
    }

    [TestMethod]
    public void StepSummary_EscapesPipesAndNewlines_WherePrefersFileThenControl()
    {
        var c = AgentContract.Build(Report(
            LayoutIssue.CreateForSource("WFL001", "UnparentedWidth", Severity.Error, "a|b.cs", 1, detail: "two\r\nlines|piped"),
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, controlName: "btnOk", detail: "runtime")), "fail");
        var lines = AgentContract.StepSummary(c).Split('\n');
        Assert.AreEqual("| rule | severity | where | message |", lines[4]);
        Assert.AreEqual("| --- | --- | --- | --- |", lines[5], "the separator row is part of the table contract");
        StringAssert.Contains(lines[6], @"a\|b.cs", "file column wins over control");
        StringAssert.Contains(lines[6], @"two  lines\|piped", "pipes escaped, CRLF folded, table stays one row per finding");
        StringAssert.Contains(lines[7], "MainForm/panelOk/btnOk", "runtime finding locates by control path");
    }

    [TestMethod]
    public void StepSummary_CapPinsNoteAndOmittedCount_AndCapAtOrAboveCountHasNoNote()
    {
        var c = AgentContract.Build(Report(
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, controlName: "c1", detail: "one"),
            LayoutIssue.Create("L002", "NoClipping", Severity.Error, controlName: "c2", detail: "two"),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning, controlName: "c3", detail: "three")), "fail");
        var capped = AgentContract.StepSummary(c, 2);
        StringAssert.Contains(capped, "| L001 | error | c1 | one |");
        Assert.IsFalse(capped.Contains("| L003 |"), "rows past the cap must not render (the fenced json still carries them)");
        StringAssert.Contains(capped, "_table capped at 2 of 3; full list in report.json_");
        var cappedLines = capped.Split('\n');
        Assert.AreEqual("", cappedLines[8], "blank line separates rows from the cap note");
        Assert.AreEqual("_table capped at 2 of 3; full list in report.json_", cappedLines[9]);
        Assert.AreEqual("", cappedLines[10], "blank line separates the note from the json fence");
        Assert.AreEqual("```json", cappedLines[11]);
        Assert.AreEqual("```", cappedLines[13]);
        Assert.AreEqual("", cappedLines[^1]);
        Assert.IsFalse(AgentContract.StepSummary(c, 3).Contains("capped"), "cap == count must not claim truncation");
    }
}
