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
}
