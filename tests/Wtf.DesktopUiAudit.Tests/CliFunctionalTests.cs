using System.Drawing;
using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit.Cli;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Functional tests for the roadmap-v3 CLI surface: check render-matrix flags,
/// init --tests scaffold generation, and diff --json — driven through Program.Main
/// (in-proc, like ReportDiffTests does).
/// </summary>
[TestClass]
public class CliFunctionalTests
{
    private static readonly string SelfDll = Assembly.GetExecutingAssembly().Location;

    private string _dir = null!;
    private string _origDir = null!;

    [TestInitialize]
    public void Setup()
    {
        // check appends .layoutguard/metrics.json to the CWD — run from a temp dir
        _origDir = Directory.GetCurrentDirectory();
        _dir = Path.Combine(Path.GetTempPath(), "WtfDesktopUiAuditCli_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
        Directory.SetCurrentDirectory(_dir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        Directory.SetCurrentDirectory(_origDir);
        try { Directory.Delete(_dir, true); } catch { }
    }

    private static int MainSilenced(params string[] args)
    {
        var origOut = Console.Out;
        var origErr = Console.Error;
        try
        {
            Console.SetOut(new StringWriter());
            Console.SetError(new StringWriter());
            return Program.Main(args);
        }
        finally
        {
            Console.SetOut(origOut);
            Console.SetError(origErr);
        }
    }

    // --- check: argument validation happens before any rendering ---

    [TestMethod]
    public void Check_MissingDll_Exits1()
        => Assert.AreEqual(1, MainSilenced("check", Path.Combine(_dir, "nope.dll")));

    [TestMethod]
    public void Check_InvalidDpi_Exits1()
        => Assert.AreEqual(1, MainSilenced("check", SelfDll, "--dpi", "abc"));

    [TestMethod]
    public void Check_DpiBelow96_Exits1()
        => Assert.AreEqual(1, MainSilenced("check", SelfDll, "--dpi", "72,120"));

    [TestMethod]
    public void Check_NonPositiveFontScale_Exits1()
        => Assert.AreEqual(1, MainSilenced("check", SelfDll, "--font-scale", "0"));

    // --- check: DPI matrix renders per variant and tags rule ids ---

    [TestMethod]
    public void Check_DpiMatrix_ProducesTaggedIssuesForBothVariants()
    {
        var outPath = Path.Combine(_dir, "matrix.json");
        var exit = MainSilenced("check", SelfDll, "--dpi", "96,120", "--format", "json", "--output", outPath);

        Assert.AreEqual(1, exit, "broken fixture forms must fail the check");
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(outPath));
        var ruleIds = doc.RootElement.GetProperty("issues")
            .EnumerateArray().Select(i => i.GetProperty("ruleId").GetString()!).ToList();

        Assert.IsTrue(ruleIds.Count > 0);
        Assert.IsTrue(ruleIds.Any(r => r.EndsWith("@dpi=96;fs=1")), string.Join(",", ruleIds.Take(5)));
        Assert.IsTrue(ruleIds.Any(r => r.EndsWith("@dpi=120;fs=1")));
    }

    // --- check: constructor convention (factory / skip hint) ---

    private static (int Exit, string Stderr) MainCaptureErr(params string[] args)
    {
        var origOut = Console.Out;
        var origErr = Console.Error;
        var err = new StringWriter();
        try
        {
            Console.SetOut(new StringWriter());
            Console.SetError(err);
            return (Program.Main(args), err.ToString());
        }
        finally
        {
            Console.SetOut(origOut);
            Console.SetError(origErr);
        }
    }

    [TestMethod]
    public void Check_FactoryForm_IsBuiltViaCreateForLayoutCheck()
    {
        var outPath = Path.Combine(_dir, "factory.json");
        var (exit, _) = MainCaptureErr("check", SelfDll, "--format", "json", "--output", outPath);

        Assert.AreEqual(1, exit);
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(outPath));
        var names = doc.RootElement.GetProperty("issues")
            .EnumerateArray().Select(i => i.GetProperty("controlName").GetString()).ToList();
        Assert.IsTrue(names.Any(n => n is "fbtnA" or "fbtnB"),
            "factory-built form must be checked: " + string.Join(",", names.Take(5)));
    }

    [TestMethod]
    public void Check_NoCtorNoFactory_SkippedWithOneLineHint()
    {
        var outPath = Path.Combine(_dir, "skip.json");
        var (_, stderr) = MainCaptureErr("check", SelfDll, "--format", "json", "--output", outPath);

        StringAssert.Contains(stderr, "Skipped UncustomableFormForTests");
        Assert.AreEqual(-1, stderr.IndexOf("MissingMethodException"), "must not dump stack traces");
    }

    // --- check: --visual final pass policy ---

    [TestMethod]
    public void Check_VisualFinalPass_SkipsFormsWithErrors()
    {
        var outPath = Path.Combine(_dir, "vis.json");
        var (_, stderr) = MainCaptureErr("check", SelfDll, "--visual", "--format", "json", "--output", outPath);

        StringAssert.Contains(stderr, "Visual pass skipped for BrokenFormForTests",
            "forms with geometry errors must not reach the slow visual pass");
    }

    [TestMethod]
    public void Check_VisualFinalPass_RunsForCleanForms()
    {
        var outPath = Path.Combine(_dir, "vis2.json");
        var (_, stderr) = MainCaptureErr("check", SelfDll, "--visual", "--format", "json", "--output", outPath);

        Assert.IsFalse(stderr.Contains("Visual pass skipped for GoodForm"),
            "the clean fixture must get its visual final pass");
    }

    // --- snapshot ---

    [TestMethod]
    public void Snapshot_CaptureThenCompare_PassesWithRenderedPixels()
    {
        // Regression: raw DrawToBitmap on an un-shown form rendered blank baselines.
        var baselineDir = Path.Combine(_dir, "baselines");
        Assert.AreEqual(0, MainSilenced("snapshot", "capture", "GoodForm", SelfDll, "--baseline-dir", baselineDir));

        // SnapshotTester nests ".layoutguard/baselines" under the given dir.
        var png = Path.Combine(baselineDir, ".layoutguard", "baselines", "GoodForm.png");
        Assert.IsTrue(File.Exists(png), "baseline file expected");

        using (var bmp = new Bitmap(png))
        {
            var distinct = new HashSet<int>();
            for (int y = 0; y < bmp.Height && distinct.Count < 2; y += 4)
                for (int x = 0; x < bmp.Width && distinct.Count < 2; x += 4)
                    distinct.Add(bmp.GetPixel(x, y).ToArgb());
            Assert.IsTrue(distinct.Count >= 2,
                "baseline must contain rendered control pixels, not a blank fill");
        }

        Assert.AreEqual(0, MainSilenced("snapshot", "compare", "GoodForm", SelfDll, "--baseline-dir", baselineDir));
    }

    [TestMethod]
    public void Snapshot_TabbedForm_CapturesEveryTabPage()
    {
        var baselineDir = Path.Combine(_dir, "tabbaselines");
        Assert.AreEqual(0, MainSilenced("snapshot", "capture", "TabbedFormForTests", SelfDll, "--baseline-dir", baselineDir));

        var dir = Path.Combine(baselineDir, ".layoutguard", "baselines");
        Assert.IsTrue(File.Exists(Path.Combine(dir, "TabbedFormForTests.png")), "initial baseline expected");
        Assert.IsTrue(File.Exists(Path.Combine(dir, "TabbedFormForTests.tabGeneral.png")), "tabGeneral baseline expected");
        Assert.IsTrue(File.Exists(Path.Combine(dir, "TabbedFormForTests.tabOverflow.png")), "tabOverflow baseline expected");

        Assert.AreEqual(0, MainSilenced("snapshot", "compare", "TabbedFormForTests", SelfDll, "--baseline-dir", baselineDir));
    }

    [TestMethod]
    public void Snapshot_CompareMissingTabBaseline_FailsWithHint()
    {
        // Capture under a fresh dir, delete one tab baseline -> compare must fail (exit 1).
        var baselineDir = Path.Combine(_dir, "tabmissing");
        Assert.AreEqual(0, MainSilenced("snapshot", "capture", "TabbedFormForTests", SelfDll, "--baseline-dir", baselineDir));
        File.Delete(Path.Combine(baselineDir, ".layoutguard", "baselines", "TabbedFormForTests.tabOverflow.png"));
        Assert.AreEqual(1, MainSilenced("snapshot", "compare", "TabbedFormForTests", SelfDll, "--baseline-dir", baselineDir));
    }

    // --- init --tests ---

    [TestMethod]
    public void Check_PseudoLocaleAndRtl_RunsAndTagsNothingExtra_ButFailsOnBrokenFixtures()
    {
        var outPath = Path.Combine(_dir, "pseudo.json");
        var exit = MainSilenced("check", SelfDll, "--pseudo-locale", "--rtl", "--format", "json", "--output", outPath);

        // no matrix => no @tags, but the inflated/RTL render must still surface the broken fixtures
        Assert.AreEqual(1, exit);
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(outPath));
        var ruleIds = doc.RootElement.GetProperty("issues")
            .EnumerateArray().Select(i => i.GetProperty("ruleId").GetString()!).ToList();
        Assert.IsTrue(ruleIds.Count > 0);
        Assert.IsTrue(ruleIds.All(r => !r.Contains('@')), string.Join(",", ruleIds.Take(3)));
    }

    [TestMethod]
    public void InitTests_GeneratesScaffold_WithCustomNamespaceAndOutput()
    {
        var outPath = Path.Combine(_dir, "Generated.cs");
        var exit = MainSilenced("init", "--tests", SelfDll, "--namespace", "Acme.LayoutTests", "--output", outPath);

        Assert.AreEqual(0, exit);
        var code = File.ReadAllText(outPath);
        StringAssert.Contains(code, "namespace Acme.LayoutTests;");
        StringAssert.Contains(code, "form.PassLayout().AssertPass();");
        StringAssert.Contains(code, "new Wtf.DesktopUiAudit.Tests.TestFixture.GoodForm()");
    }

    [TestMethod]
    public void InitTests_DefaultNamespace_IsSanitizedAssemblyName()
    {
        MainSilenced("init", "--tests", SelfDll, "--output", Path.Combine(_dir, "Default.cs"));

        StringAssert.Contains(File.ReadAllText(Path.Combine(_dir, "Default.cs")),
            "namespace Wtf_DesktopUiAudit_Tests.LayoutTests;");
    }

    [TestMethod]
    public void InitTests_MissingDll_Exits1()
        => Assert.AreEqual(1, MainSilenced("init", "--tests", Path.Combine(_dir, "nope.dll")));

    [TestMethod]
    public void InitTests_NoArgs_PrintsUsageExit0()
        => Assert.AreEqual(0, MainSilenced("init", "--tests"));

    // --- diff --json: fixed issues are reported, exit 0 when nothing was added ---

    [TestMethod]
    public void DiffJson_RemovedIssues_Exit0AndListed()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap");
        var beforePath = Path.Combine(_dir, "before.json");
        var afterPath = Path.Combine(_dir, "after.json");
        Wtf.DesktopUiAudit.Reporters.JsonReporter.Save(new LayoutReport(new[] { issue, issue }, Array.Empty<ControlRect>()), beforePath);
        Wtf.DesktopUiAudit.Reporters.JsonReporter.Save(new LayoutReport(new[] { issue }, Array.Empty<ControlRect>()), afterPath);

        var origOut = Console.Out;
        var captured = new StringWriter();
        Console.SetOut(captured);
        int exit;
        try { exit = Program.Main(new[] { "diff", beforePath, afterPath, "--json" }); }
        finally { Console.SetOut(origOut); }

        Assert.AreEqual(0, exit, "fixes must not fail the gate");
        using var doc = System.Text.Json.JsonDocument.Parse(captured.ToString());
        Assert.AreEqual(0, doc.RootElement.GetProperty("added").GetInt32());
        Assert.AreEqual(1, doc.RootElement.GetProperty("removed").GetInt32());
        Assert.AreEqual("btn1", doc.RootElement.GetProperty("removedIssues")[0].GetProperty("control").GetString());
    }

    // --- check --baseline: jest-pattern gating (capture → gate added → re-take) ---

    [TestMethod]
    public void CheckBaseline_GatesAddedAndUpdates()
    {
        var cur = Path.Combine(_dir, "cur.json");
        MainSilenced("check", SelfDll, "--form", "A11yBrokenForm", "--format", "json", "--output", cur);
        var full = Wtf.DesktopUiAudit.Reporters.JsonReporter.Parse(File.ReadAllText(cur));
        Assert.IsTrue(full.Issues.Count > 0, "fixture must produce issues");

        // Baseline missing one issue -> the next run must read it as ADDED.
        var bl = Path.Combine(_dir, "baseline.json");
        Wtf.DesktopUiAudit.Reporters.JsonReporter.Save(
            new LayoutReport(full.Issues.Skip(1).ToList(), full.Controls), bl);

        Assert.AreEqual(1, MainSilenced("check", SelfDll, "--form", "A11yBrokenForm", "--baseline", bl),
            "added issues must gate the check");
        // retake must be a full-assembly run (guard below rejects scoped retakes)
        Assert.AreEqual(0, MainSilenced("check", SelfDll, "--baseline", bl, "--update-baseline"),
            "--update-baseline must accept and re-take");
        Assert.AreEqual(0, MainSilenced("check", SelfDll, "--form", "A11yBrokenForm", "--baseline", bl),
            "re-taken baseline must be green again");
    }

    [TestMethod]
    public void CheckBaseline_ConfigKey_AutoGates()
    {
        File.WriteAllText(Path.Combine(_dir, ".layoutguard.json"),
            "{ \"version\": \"2.0\", \"baseline\": \".layoutguard/baseline.json\" }");
        Assert.AreEqual(0, MainSilenced("check", SelfDll, "--form", "A11yBrokenForm"));
        Assert.IsTrue(File.Exists(Path.Combine(_dir, ".layoutguard", "baseline.json")),
            "baseline from config must be captured on first run");
        Assert.AreEqual(0, MainSilenced("check", SelfDll, "--form", "A11yBrokenForm"));
    }

    [TestMethod]
    public void CheckUpdateBaseline_ScopedRun_Exit1()
        => Assert.AreEqual(1, MainSilenced("check", SelfDll, "--form", "A11yBrokenForm",
            "--baseline", Path.Combine(_dir, "bl.json"), "--update-baseline"),
            "a scoped retake would silently shrink the baseline");

    // --- init --agents: managed AGENTS.md block + embedded skill file ---

    [TestMethod]
    public void InitAgents_CreatesBlockAndSkill()
    {
        Assert.AreEqual(0, MainSilenced("init", "--agents"));

        var agents = File.ReadAllText(Path.Combine(_dir, "AGENTS.md"));
        StringAssert.Contains(agents, AgentsBlock.Start);
        StringAssert.Contains(agents, AgentsBlock.End);
        StringAssert.Contains(agents, "wtf-desktop-ui-audit check");

        var skill = File.ReadAllText(Path.Combine(_dir, ".claude", "skills", "wtf-desktop-ui-audit", "SKILL.md"));
        StringAssert.Contains(skill, "name: wtf-desktop-ui-audit");
        StringAssert.Contains(File.ReadAllText(Path.Combine(_dir, ".opencode", "skills", "wtf-desktop-ui-audit", "SKILL.md")), "name: wtf-desktop-ui-audit");
        StringAssert.Contains(File.ReadAllText(Path.Combine(_dir, ".hermes", "skills", "wtf-desktop-ui-audit", "SKILL.md")), "name: wtf-desktop-ui-audit");

        // --agents must not also create the config file
        Assert.IsFalse(File.Exists(Path.Combine(_dir, ".layoutguard.json")));
        // CLAUDE.md is mirrored only when the project already has one - never created
        Assert.IsFalse(File.Exists(Path.Combine(_dir, "CLAUDE.md")));
    }

    [TestMethod]
    public void InitAgents_ExistingClaudeMd_MirrorsBlock()
    {
        File.WriteAllText(Path.Combine(_dir, "CLAUDE.md"), "# Project rules\nkeep me\n");
        Assert.AreEqual(0, MainSilenced("init", "--agents"));

        var claude = File.ReadAllText(Path.Combine(_dir, "CLAUDE.md"));
        StringAssert.Contains(claude, "keep me");
        StringAssert.Contains(claude, AgentsBlock.Start);
        StringAssert.Contains(claude, "--update-baseline");
    }

    [TestMethod]
    public void InitAgents_ClaudeMdStrayStartMarker_StillInstalls()
    {
        // Broken file: start marker without its end pair - fresh block is appended after it.
        File.WriteAllText(Path.Combine(_dir, "CLAUDE.md"),
            "keep\n" + AgentsBlock.Start + "\ndangling\n");
        Assert.AreEqual(0, MainSilenced("init", "--agents"));

        var claude = File.ReadAllText(Path.Combine(_dir, "CLAUDE.md"));
        StringAssert.Contains(claude, "keep");
        StringAssert.Contains(claude, AgentsBlock.End);
        StringAssert.Contains(claude, "--update-baseline");
    }

    [TestMethod]
    public void InitAgentsAndMcp_CombinedFlags_DoBoth()
    {
        Assert.AreEqual(0, MainSilenced("init", "--agents", "--mcp"));

        StringAssert.Contains(File.ReadAllText(Path.Combine(_dir, "AGENTS.md")), AgentsBlock.Start);
        StringAssert.Contains(File.ReadAllText(Path.Combine(_dir, ".mcp.json")), "\"wtf-desktop-ui-audit\"");
    }

    [TestMethod]
    public void InitAgents_ReplacesExistingBlock_PreservesUserText_IsIdempotent()
    {
        var agentsPath = Path.Combine(_dir, "AGENTS.md");
        File.WriteAllText(agentsPath,
            "# My repo\n\nhuman text\n\n<!-- wtf-desktop-ui-audit:start -->\nstale\n<!-- wtf-desktop-ui-audit:end -->\ntail\n");

        Assert.AreEqual(0, MainSilenced("init", "--agents"));
        var text = File.ReadAllText(agentsPath);
        StringAssert.Contains(text, "# My repo");
        StringAssert.Contains(text, "human text");
        StringAssert.Contains(text, "tail");
        Assert.IsFalse(text.Contains("stale"), "stale block content must be replaced");

        Assert.AreEqual(0, MainSilenced("init", "--agents"));
        text = File.ReadAllText(agentsPath);
        Assert.AreEqual(1, text.Split(AgentsBlock.Start).Length - 1, "block must not duplicate");
    }

    [TestMethod]
    public void AgentsBlock_StrayStartMarker_AppendsFreshPair()
    {
        // stray start stays in place (Install warns); a complete pair is appended after it
        var result = AgentsBlock.ReplaceOrAppend("text\n" + AgentsBlock.Start + "\n", AgentsBlock.Block);
        Assert.AreEqual(2, result.Split(AgentsBlock.Start).Length - 1);
        Assert.AreEqual(1, result.Split(AgentsBlock.End).Length - 1);
        StringAssert.Contains(result, "text");
    }

    [TestMethod]
    public void AgentsBlock_LegacyRenamedMarkers_ReplacedInPlace()
    {
        // a project installed before the 2.0.0 rename keeps the old markers; upgrading must
        // swap that block, not append a second managed block next to it
        var result = AgentsBlock.ReplaceOrAppend(
            "# My repo\n\n<!-- layoutguard:start -->\nstale\n<!-- layoutguard:end -->\ntail\n",
            AgentsBlock.Block);

        StringAssert.Contains(result, AgentsBlock.Start);
        StringAssert.Contains(result, "tail");
        Assert.IsFalse(result.Contains("layoutguard:start"), "legacy marker must be gone");
        Assert.IsFalse(result.Contains("stale"), "legacy block content must be replaced");
        Assert.AreEqual(1, result.Split(AgentsBlock.Start).Length - 1);
    }

    // --- check --form / --changed: scope the assembly scan to touched forms ---

    [TestMethod]
    public void Check_FormFilter_RestrictsToThatForm()
    {
        var allPath = Path.Combine(_dir, "all.json");
        var scopedPath = Path.Combine(_dir, "scoped.json");
        MainSilenced("check", SelfDll, "--format", "json", "--output", allPath);

        Assert.AreEqual(1, MainSilenced("check", SelfDll, "--form", "A11yBrokenForm", "--format", "json", "--output", scopedPath),
            "the broken fixture must still fail when scoped");
        using var all = System.Text.Json.JsonDocument.Parse(File.ReadAllText(allPath));
        using var scoped = System.Text.Json.JsonDocument.Parse(File.ReadAllText(scopedPath));
        Assert.IsTrue(scoped.RootElement.GetProperty("issues").GetArrayLength() > 0);
        Assert.IsTrue(scoped.RootElement.GetProperty("controls").GetArrayLength()
            < all.RootElement.GetProperty("controls").GetArrayLength());
    }

    [TestMethod]
    public void Check_FormFilter_NoMatch_Exits1()
    {
        var (exit, err) = MainCaptureErr("check", SelfDll, "--form", "NoSuchFormXyz");
        Assert.AreEqual(1, exit);
        StringAssert.Contains(err, "no public forms match");
    }

    [TestMethod]
    public void ToFormNames_MapsDesignerAndCsStems()
    {
        var names = Program.ToFormNames(new[]
        {
            "src/Foo.Designer.cs", "src/Foo.cs", "src/IBarForm.cs", "readme.md", "x/Bar.designer.cs", "a/b/Deep.Designer.cs",
        }).ToList();
        CollectionAssert.AreEquivalent(new[] { "Foo", "Foo", "IBarForm", "Bar", "Deep" }, names);
    }

    // --- --format summary: compact per-rule lines, counts match json ---

    [TestMethod]
    public void SummaryReporter_GroupsByRule_WithCappedSamples()
    {
        var issues = new[]
        {
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "d1"),
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn2", "Button", "d2"),
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn3", "Button", "d3"),
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn4", "Button", "d4"),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning, "panel1", "Panel", "line1\nline2"),
        };
        var text = Wtf.DesktopUiAudit.Reporters.SummaryReporter.Serialize(
            new LayoutReport(issues, Array.Empty<ControlRect>()));

        StringAssert.Contains(text, "5 issue(s)");
        StringAssert.Contains(text, "L001 NoOverlaps [Error] x4");
        StringAssert.Contains(text, "btn1: d1");
        StringAssert.Contains(text, "panel1: line1 line2", "detail must collapse to one line");
        Assert.IsFalse(text.Contains("btn4"), "samples are capped at 3 per rule");
        // header + (rule + 3 capped samples) + (rule + 1 sample) = 7 lines
        Assert.AreEqual(7, text.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.IsFalse(text.Any(c => c > 127), "machine-readable framing must be ASCII");
    }

    [TestMethod]
    public void SummaryReporter_Empty_PrintsPassLine()
    {
        var text = Wtf.DesktopUiAudit.Reporters.SummaryReporter.Serialize(
            new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>()));
        StringAssert.Contains(text, "PASS");
        StringAssert.Contains(text, "0 issue(s)");
    }

    [TestMethod]
    public void Check_SummaryFormat_CountsMatchJson()
    {
        var jsonPath = Path.Combine(_dir, "counts.json");
        var summaryPath = Path.Combine(_dir, "counts.txt");
        MainSilenced("check", SelfDll, "--format", "json", "--output", jsonPath);
        Assert.AreEqual(1, MainSilenced("check", SelfDll, "--format", "summary", "--output", summaryPath));

        var text = File.ReadAllText(summaryPath);
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(jsonPath));
        var total = doc.RootElement.GetProperty("issues").GetArrayLength();
        StringAssert.Contains(text, $"{total} issue(s)");
        var sum = text.Split('\n')
            .Where(l => l.Contains(" x", StringComparison.Ordinal))
            .Select(l => int.Parse(l[(l.LastIndexOf(" x", StringComparison.Ordinal) + 2)..].Trim()))
            .Sum();
        Assert.AreEqual(total, sum, "per-rule counts must add up to the json total");
    }

    // --- --screenshot: PNGs for multimodal review ---

    [TestMethod]
    public void Check_Screenshot_WritesPngsPerForm()
    {
        var shots = Path.Combine(_dir, "shots");
        MainSilenced("check", SelfDll, "--form", "GoodForm,A11yGoodForm",
            "--screenshot", shots, "--format", "summary", "--output", Path.Combine(_dir, "x.txt"));

        var files = Directory.GetFiles(shots, "*.png");
        Assert.AreEqual(2, files.Length);
        foreach (var f in files)
        {
            var bytes = File.ReadAllBytes(f);
            Assert.IsTrue(bytes.Length > 100 && bytes[0] == 0x89 && bytes[1] == (byte)'P', $"not a PNG: {f}");
        }
    }

    [TestMethod]
    public void Check_Screenshot_MatrixTagsVariantNames()
    {
        var shots = Path.Combine(_dir, "shots2");
        MainSilenced("check", SelfDll, "--form", "GoodForm", "--dpi", "96,120",
            "--screenshot", shots, "--format", "summary", "--output", Path.Combine(_dir, "y.txt"));

        var names = Directory.GetFiles(shots, "*.png").Select(Path.GetFileName).OrderBy(n => n).ToArray();
        CollectionAssert.AreEqual(new[] { "GoodForm@dpi=120;fs=1.png", "GoodForm@dpi=96;fs=1.png" }, names);
    }

    // --- --exclude-rules: per-run rule exclusion (id, glob, unknown id) ---

    [TestMethod]
    public void Check_ExcludeRules_RemovesRuleGroups()
    {
        var basePath = Path.Combine(_dir, "excl-base.txt");
        var exclPath = Path.Combine(_dir, "excl-one.txt");
        Assert.AreEqual(1, MainSilenced("check", SelfDll, "--form", "A11yBrokenForm",
            "--format", "summary", "--output", basePath));
        Assert.AreEqual(1, MainSilenced("check", SelfDll, "--form", "A11yBrokenForm",
            "--format", "summary", "--exclude-rules", "A11y002", "--output", exclPath));

        var baseText = File.ReadAllText(basePath);
        var exclText = File.ReadAllText(exclPath);
        StringAssert.Contains(baseText, "A11y002 ");
        Assert.IsFalse(exclText.Contains("A11y002 "), "excluded rule must not appear");
        StringAssert.Contains(exclText, "A11y005 ", "other rules keep running");

        // glob
        var globPath = Path.Combine(_dir, "excl-glob.txt");
        MainSilenced("check", SelfDll, "--form", "A11yBrokenForm",
            "--format", "summary", "--exclude-rules", "A11y*", "--output", globPath);
        Assert.IsFalse(File.ReadAllText(globPath).Contains("A11y"));

        // unknown id: no-op, report unchanged
        var unknownPath = Path.Combine(_dir, "excl-unknown.txt");
        MainSilenced("check", SelfDll, "--form", "A11yBrokenForm",
            "--format", "summary", "--exclude-rules", "NOPE999", "--output", unknownPath);
        Assert.AreEqual(baseText, File.ReadAllText(unknownPath));
    }

    // --- .layoutguard.json "suppress": persistent report-level triage ---

    [TestMethod]
    public void Check_ConfigSuppressions_HonorRuleAndControl_IgnoreMismatchedForm()
    {
        File.WriteAllText(Path.Combine(_dir, ".layoutguard.json"),
            """
            { "suppress": [
                { "rule": "A11y002", "control": "unnamedButton", "why": "icon button" },
                { "rule": "A11y005", "form": "SomeOtherForm", "why": "must not match" }
            ] }
            """);

        var outSb = new StringWriter();
        var origOut = Console.Out;
        int rc;
        try
        {
            Console.SetOut(outSb);
            rc = Program.Main(new[] { "check", SelfDll, "--form", "A11yBrokenForm", "--format", "summary" });
        }
        finally { Console.SetOut(origOut); }

        var text = outSb.ToString();
        Assert.AreEqual(1, rc, "remaining issues still fail the gate");
        Assert.IsFalse(text.Contains("unnamedButton"), "rule+control entry must suppress that issue");
        Assert.IsTrue(text.Contains("suppressed: 1"), "exactly one issue suppressed (form-mismatched entry must not match)");
        StringAssert.Contains(text, "A11y005 ", "other rules keep running");
    }

    // --- mcp: JSON-RPC subset over HandleLine (no pipes needed) ---

    [TestMethod]
    public void Mcp_Initialize_EchoesIdAndServerInfo()
    {
        var resp = System.Text.Json.JsonDocument.Parse(McpServer.HandleLine(
            """{"jsonrpc":"2.0","id":7,"method":"initialize","params":{"protocolVersion":"2025-03-26","capabilities":{},"clientInfo":{"name":"t","version":"1"}}}""")!);
        Assert.AreEqual(7, resp.RootElement.GetProperty("id").GetInt32());
        var result = resp.RootElement.GetProperty("result");
        Assert.AreEqual("2025-03-26", result.GetProperty("protocolVersion").GetString());
        Assert.AreEqual("wtf-desktop-ui-audit", result.GetProperty("serverInfo").GetProperty("name").GetString());
        Assert.IsTrue(result.GetProperty("capabilities").TryGetProperty("tools", out _));
    }

    [TestMethod]
    public void Mcp_ToolsList_ExposesSixTools_CheckRequiresDll()
    {
        var resp = System.Text.Json.JsonDocument.Parse(McpServer.HandleLine("""{"jsonrpc":"2.0","id":"x","method":"tools/list"}""")!);
        var tools = resp.RootElement.GetProperty("result").GetProperty("tools");
        Assert.AreEqual(6, tools.GetArrayLength());
        var check = tools.EnumerateArray().First(t => t.GetProperty("name").GetString() == "check");
        Assert.IsTrue(check.GetProperty("inputSchema").GetProperty("properties").TryGetProperty("dll", out _));
        Assert.AreEqual("dll", check.GetProperty("inputSchema").GetProperty("required")[0].GetString());
        var wpf = tools.EnumerateArray().First(t => t.GetProperty("name").GetString() == "check_wpf");
        Assert.IsTrue(wpf.GetProperty("inputSchema").GetProperty("properties").TryGetProperty("xaml", out _));
    }

    [TestMethod]
    public void Mcp_ToolsCall_CheckWpf_OverlappingButtons_ReturnsWpf004()
    {
        // Doubles as the proof that code-behind markup (x:Class + Click) parses through MCP.
        var path = Path.Combine(Path.GetTempPath(), "lg_mcp_wpf_" + Guid.NewGuid().ToString("N") + ".xaml");
        File.WriteAllText(path,
            """<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" """ +
            """xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" """ +
            """x:Class="App.MainWin" Width="300" Height="150"><Canvas>""" +
            """<Button Canvas.Left="10" Canvas.Top="10" Width="100" Height="40" Click="A_Click"/>""" +
            """<Button Canvas.Left="50" Canvas.Top="20" Width="100" Height="40" Click="B_Click"/>""" +
            """</Canvas></Window>""");
        try
        {
            var line = System.Text.Json.JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0",
                id = 9,
                method = "tools/call",
                @params = new { name = "check_wpf", arguments = new { xaml = path, excludeRules = "A11y002,A11y004,A11y005" } },
            });
            var resp = System.Text.Json.JsonDocument.Parse(McpServer.HandleLine(line)!);
            var result = resp.RootElement.GetProperty("result");
            var text = result.GetProperty("content")[0].GetProperty("text").GetString()!;
            StringAssert.Contains(text, "WPF004");
            Assert.IsFalse(result.GetProperty("isError").GetBoolean());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Mcp_ToolsCall_CheckWpf_UnloadableXaml_ReturnsErrorText()
    {
        // The command handlers report failures on stderr (Console.Error); RunCaptured only
        // swapped Console.Out, so a check that could not even load its XAML reached the MCP
        // client as empty output plus an exit code, with no reason anywhere.
        var path = Path.Combine(Path.GetTempPath(), "lg_mcp_badxaml_" + Guid.NewGuid().ToString("N") + ".xaml");
        File.WriteAllText(path,
            """<uc:Thing xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" """ +
            """xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" """ +
            """xmlns:uc="clr-namespace:NoSuch;assembly=NoSuchAssembly" Width="10" Height="10"/>""");
        try
        {
            var line = System.Text.Json.JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0",
                id = 11,
                method = "tools/call",
                @params = new { name = "check_wpf", arguments = new { xaml = path } },
            });
            var resp = System.Text.Json.JsonDocument.Parse(McpServer.HandleLine(line)!);
            var text = resp.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
            StringAssert.Contains(text, "Error:");
            StringAssert.Contains(text, "exit code: 1");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public void Mcp_ToolsCall_Rules_ReturnsRuleTableText()
    {
        var resp = System.Text.Json.JsonDocument.Parse(McpServer.HandleLine(
            """{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"rules"}}""")!);
        var result = resp.RootElement.GetProperty("result");
        StringAssert.Contains(result.GetProperty("content")[0].GetProperty("text").GetString()!, "L001");
        Assert.IsFalse(result.GetProperty("isError").GetBoolean());
    }

    [TestMethod]
    public void Mcp_ToolsCall_Check_ReturnsSummaryAndExitCode()
    {
        var line = System.Text.Json.JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 2,
            method = "tools/call",
            @params = new { name = "check", arguments = new { dll = SelfDll, forms = "A11yBrokenForm" } },
        });
        var resp = System.Text.Json.JsonDocument.Parse(McpServer.HandleLine(line)!);
        var text = resp.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        StringAssert.Contains(text, "wtf-desktop-ui-audit:", "default format is summary");
        StringAssert.Contains(text, "exit code: 1");
    }

    [TestMethod]
    public void Mcp_ToolsCall_Check_FormatJson_ReturnsParseableJson()
    {
        var line = System.Text.Json.JsonSerializer.Serialize(new
        {
            jsonrpc = "2.0",
            id = 2,
            method = "tools/call",
            @params = new { name = "check", arguments = new { dll = SelfDll, forms = "A11yBrokenForm", format = "json" } },
        });
        var resp = System.Text.Json.JsonDocument.Parse(McpServer.HandleLine(line)!);
        var text = resp.RootElement.GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString()!;
        using var doc = System.Text.Json.JsonDocument.Parse(text[..text.LastIndexOf("exit code:", StringComparison.Ordinal)]);
        Assert.IsTrue(doc.RootElement.TryGetProperty("issues", out _));
    }

    [TestMethod]
    public void Mcp_NotificationsAndErrors()
    {
        Assert.IsNull(McpServer.HandleLine("""{"jsonrpc":"2.0","method":"notifications/initialized"}"""));
        StringAssert.Contains(McpServer.HandleLine("""{"jsonrpc":"2.0","id":3,"method":"bogus"}""")!, "-32601");
        StringAssert.Contains(McpServer.HandleLine("not json")!, "-32700");
    }

    [TestMethod]
    public void Mcp_UnknownTool_IsErrorContent()
    {
        var resp = System.Text.Json.JsonDocument.Parse(McpServer.HandleLine(
            """{"jsonrpc":"2.0","id":4,"method":"tools/call","params":{"name":"nope"}}""")!);
        Assert.IsTrue(resp.RootElement.GetProperty("result").GetProperty("isError").GetBoolean());
    }

    [TestMethod]
    public void InitMcp_WritesMcpJson_MergingUnrelatedKeys()
    {
        var mcpPath = Path.Combine(_dir, ".mcp.json");
        File.WriteAllText(mcpPath, """{"other": {"keep": 1}}""");

        Assert.AreEqual(0, MainSilenced("init", "--mcp"));
        using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(mcpPath));
        Assert.AreEqual(1, doc.RootElement.GetProperty("other").GetProperty("keep").GetInt32());
        Assert.AreEqual("mcp", doc.RootElement.GetProperty("mcpServers").GetProperty("wtf-desktop-ui-audit").GetProperty("args")[0].GetString());
    }
}
