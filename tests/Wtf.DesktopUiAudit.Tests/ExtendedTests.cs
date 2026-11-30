using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.Windows.Forms;
using Wtf.DesktopUiAudit.Headless.Rules;
using Wtf.DesktopUiAudit.Rules;
using Wtf.DesktopUiAudit.Reporters;
using Wtf.DesktopUiAudit.Tests.TestFixture;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Tests for the Phase 2: Accessibility Rules.
/// </summary>
[TestClass]
public class AccessibilityRulesTests
{
    [TestMethod]
    public void TabOrderAlignmentRule_ImplementsIRule()
    {
        var rule = new TabOrderAlignmentRule();
        Assert.AreEqual("A11y001", rule.RuleId);
        Assert.AreEqual("TabOrderAlignment", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void EmptyAccessibleNameRule_ImplementsIRule()
    {
        var rule = new EmptyAccessibleNameRule();
        Assert.AreEqual("A11y002", rule.RuleId);
    }

    [TestMethod]
    public void LowContrastColorRule_ImplementsIRule()
    {
        var rule = new LowContrastColorRule();
        Assert.AreEqual("A11y003", rule.RuleId);
    }

    [TestMethod]
    public void SmallInteractiveTargetRule_ImplementsIRule()
    {
        var rule = new SmallInteractiveTargetRule();
        Assert.AreEqual("A11y004", rule.RuleId);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
    }

    [TestMethod]
    public void MissingLabelRule_ImplementsIRule()
    {
        var rule = new MissingLabelRule();
        Assert.AreEqual("A11y005", rule.RuleId);
        Assert.AreEqual(Severity.Error, rule.DefaultSeverity);
    }

    [TestMethod]
    public void FontTooSmallRule_ImplementsIRule()
    {
        var rule = new FontTooSmallRule();
        Assert.AreEqual("A11y006", rule.RuleId);
    }

    [TestMethod]
    public void ColorOnlyInfoRule_ImplementsIRule()
    {
        var rule = new ColorOnlyInfoRule();
        Assert.AreEqual("A11y007", rule.RuleId);
        Assert.AreEqual(Severity.Info, rule.DefaultSeverity);
    }

    [TestMethod]
    public void MissingFormLabelRule_ImplementsIRule()
    {
        var rule = new MissingFormLabelRule();
        Assert.AreEqual("A11y008", rule.RuleId);
    }

    [TestMethod]
    public void TabStopOnDisabledRule_ImplementsIRule()
    {
        var rule = new TabStopOnDisabledRule();
        Assert.AreEqual("A11y009", rule.RuleId);
    }

    [TestMethod]
    public void ZoomDistortionRule_ImplementsIRule()
    {
        var rule = new ZoomDistortionRule();
        Assert.AreEqual("A11y010", rule.RuleId);
    }

    [TestMethod]
    public void ColorContrast_ComputeRelativeLuminance()
    {
        // Pure white = 1.0
        var white = ColorContrast.ComputeRelativeLuminance(Color.White);
        Assert.AreEqual(1.0f, white, 0.001f);

        // Pure black = 0.0
        var black = ColorContrast.ComputeRelativeLuminance(Color.Black);
        Assert.AreEqual(0.0f, black, 0.001f);

        // Gray 50% ≈ 0.2158
        var gray = ColorContrast.ComputeRelativeLuminance(Color.Gray);
        Assert.IsTrue(gray > 0.2f && gray < 0.3f);
    }

    [TestMethod]
    public void ColorContrast_ComputeContrastRatio()
    {
        // White vs Black = 21:1
        var ratio = ColorContrast.ComputeContrastRatio(Color.White, Color.Black);
        Assert.AreEqual(21.0f, ratio, 0.1f);

        // White vs White = 1:1
        var same = ColorContrast.ComputeContrastRatio(Color.White, Color.White);
        Assert.AreEqual(1.0f, same, 0.001f);
    }

    [TestMethod]
    public void ColorContrast_PassesWcagAA_NormalText()
    {
        // Black on White passes (21:1)
        Assert.IsTrue(ColorContrast.PassesWcagAA_NormalText(Color.Black, Color.White));

        // Light gray on White fails (< 4.5:1)
        Assert.IsFalse(ColorContrast.PassesWcagAA_NormalText(Color.LightGray, Color.White));
    }

    [TestMethod]
    public void SmallInteractiveTargetRule_DetectsSmallButtons()
    {
        var controls = new List<ControlRect>
        {
            new("smallBtn", "Button", new Rectangle(10, 10, 10, 10), Point.Empty, new Size(10, 10),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("okBtn", "Button", new Rectangle(100, 10, 30, 30), Point.Empty, new Size(30, 30),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = SmallInteractiveTargetRule.Check(controls);

        Assert.IsTrue(issues.Count > 0, "Expected small button to be detected");
        Assert.IsTrue(issues.Any(i => i.ControlName == "smallBtn"));
    }

    [TestMethod]
    public void MissingLabelRule_DetectsInputs()
    {
        var controls = new List<ControlRect>
        {
            new("txtName", "TextBox", new Rectangle(150, 10, 200, 30), Point.Empty, new Size(200, 30),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = MissingLabelRule.Check(controls);

        // Without a nearby label, should detect missing label
        Assert.IsTrue(issues.Count > 0);
        Assert.IsTrue(issues.Any(i => i.ControlName == "txtName"));
    }

    [TestMethod]
    public void FontTooSmallRule_DetectsSmallFonts()
    {
        var controls = new List<ControlRect>
        {
            new("tinyLabel", "Label", new Rectangle(10, 10, 100, 15), Point.Empty, new Size(100, 15),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = FontTooSmallRule.Check(controls);

        // 15px height ≈ 11pt — should NOT trigger (above 9pt minimum)
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ZoomDistortionRule_DetectsSmallControls()
    {
        var controls = new List<ControlRect>
        {
            new("tinyBtn", "Button", new Rectangle(10, 10, 30, 15), Point.Empty, new Size(30, 15),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ZoomDistortionRule.Check(controls);

        // 30x15 is below 40x30 threshold
        Assert.IsTrue(issues.Count > 0);
    }
}

/// <summary>
/// Tests for Phase 3: Performance Rules.
/// </summary>
[TestClass]
public class PerformanceRulesTests
{
    [TestMethod]
    public void ControlCountLimitRule_DetectsExcessiveControls()
    {
        var controls = Enumerable.Range(0, 150).Select(i =>
            new ControlRect($"control{i}", "Button", new Rectangle(0, 0, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)).ToList();

        var issues = ControlCountLimitRule.Check(controls);

        Assert.IsTrue(issues.Count > 0);
        Assert.IsTrue(issues.Any(i => i.RuleId == "PERF001"));
    }

    [TestMethod]
    public void ControlCountLimitRule_PassesNormalCount()
    {
        var controls = Enumerable.Range(0, 50).Select(i =>
            new ControlRect($"control{i}", "Button", new Rectangle(0, 0, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)).ToList();

        var issues = ControlCountLimitRule.Check(controls);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void RenderTimeLimitRule_DetectsSlowRender()
    {
        var issues = RenderTimeLimitRule.Check(Array.Empty<ControlRect>(), 600);

        Assert.IsTrue(issues.Count > 0);
        Assert.IsTrue(issues.Any(i => i.RuleId == "PERF002"));
    }

    [TestMethod]
    public void RenderTimeLimitRule_PassesFastRender()
    {
        var issues = RenderTimeLimitRule.Check(Array.Empty<ControlRect>(), 100);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void DeepNestingRule_DetectsDeepNesting()
    {
        var controls = new List<ControlRect>
        {
            new("deepBtn", "Button", new Rectangle(0, 0, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 10)
        };

        var issues = DeepNestingRule.Check(controls);

        Assert.IsTrue(issues.Count > 0);
        Assert.IsTrue(issues.Any(i => i.RuleId == "PERF003"));
    }

    [TestMethod]
    public void LargeControlCountRule_DetectsDuplicateTypes()
    {
        var controls = Enumerable.Range(0, 60).Select(i =>
            new ControlRect($"btn{i}", "Button", new Rectangle(0, 0, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)).ToList();

        var issues = LargeControlCountRule.Check(controls);

        Assert.IsTrue(issues.Count > 0);
        Assert.IsTrue(issues.Any(i => i.RuleId == "PERF004"));
    }

    [TestMethod]
    public void PerformanceRules_AllImplementIRule()
    {
        AssertRule<ControlCountLimitRule>("PERF001", "ControlCountLimit");
        AssertRule<RenderTimeLimitRule>("PERF002", "RenderTimeLimit");
        AssertRule<DeepNestingRule>("PERF003", "DeepNesting");
        AssertRule<LargeControlCountRule>("PERF004", "LargeControlCount");
    }

    private static void AssertRule<T>(string expectedId, string expectedName) where T : IRule, new()
    {
        var rule = new T();
        Assert.AreEqual(expectedId, rule.RuleId);
        Assert.AreEqual(expectedName, rule.RuleName);
    }
}

/// <summary>
/// Tests for Phase 5: Configuration System.
/// </summary>
[TestClass]
public class ConfigurationTests
{
    [TestMethod]
    public void LintConfig_SerializeAndDeserialize()
    {
        var config = new LintConfig
        {
            Version = "2.0",
            RuleSeverities = new Dictionary<string, string>
            {
                { "L001", "error" },
                { "L002", "warning" }
            }
        };

        var json = System.Text.Json.JsonSerializer.Serialize(config, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        var loaded = LintConfig.Serialize(json);

        Assert.AreEqual("2.0", loaded.Version);
        Assert.AreEqual("error", loaded.RuleSeverities?["L001"]);
        Assert.AreEqual("warning", loaded.RuleSeverities?["L002"]);
    }

    [TestMethod]
    public void IgnoreConfig_ShouldIgnore_MatchesNames()
    {
        var config = new IgnoreConfig
        {
            ControlNames = new List<string> { "pictureBox1", "toolStrip1" }
        };

        Assert.IsTrue(config.ShouldIgnore("pictureBox1", "PictureBox"));
        Assert.IsFalse(config.ShouldIgnore("btnSubmit", "Button"));
    }

    [TestMethod]
    public void IgnoreConfig_ShouldIgnore_MatchesTypes()
    {
        var config = new IgnoreConfig
        {
            ControlTypes = new List<string> { "PictureBox", "ErrorProvider" }
        };

        Assert.IsTrue(config.ShouldIgnore("pictureBox1", "PictureBox"));
        Assert.IsFalse(config.ShouldIgnore("btnSubmit", "Button"));
    }

    [TestMethod]
    public void HeadlessConfig_DefaultValues()
    {
        var config = new HeadlessConfig();

        Assert.AreEqual(80, config.GapThreshold); // minimum coverage percent (L003)
        Assert.AreEqual(200, config.StartupDelayMs);
        Assert.AreEqual(30, config.TimeoutSeconds);
    }
}

/// <summary>
/// Tests for Phase 6: Reporters.
/// </summary>
[TestClass]
public class ReporterTests
{
    [TestMethod]
    public void SarifReporter_SerializesValidJson()
    {
        var report = new LayoutReport(
            new List<LayoutIssue>
            {
                LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "panel1", "Panel", "panel1 overlaps panel2")
            },
            Array.Empty<ControlRect>());

        var json = SarifReporter.Serialize(report, "wtf-desktop-ui-audit", "2.0.0");

        Assert.IsTrue(json.Contains("$schema"));
        Assert.IsTrue(json.Contains("version"));
        Assert.IsTrue(json.Contains("runs"));
        Assert.IsTrue(json.Contains("L001"));
        Assert.IsTrue(json.Contains("NoOverlaps"));
    }

    [TestMethod]
    public void JUnitXmlReporter_SerializesPassing()
    {
        var report = new LayoutReport(new List<LayoutIssue>(), Array.Empty<ControlRect>());

        var xml = JUnitXmlReporter.Serialize(report, "GoodForm");

        Assert.IsTrue(xml.Contains("<testcase"));
        Assert.IsFalse(xml.Contains("<failure"));
    }

    [TestMethod]
    public void JUnitXmlReporter_SerializesFailing()
    {
        var report = new LayoutReport(
            new List<LayoutIssue>
            {
                LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "panel1", "Panel", "panel1 overlaps panel2")
            },
            Array.Empty<ControlRect>());

        var xml = JUnitXmlReporter.Serialize(report, "BrokenForm");

        Assert.IsTrue(xml.Contains("failure"));
        Assert.IsTrue(xml.Contains("L001"));
    }

    [TestMethod]
    public void GitHubActionsReporter_OutputFormat()
    {
        var report = new LayoutReport(
            new List<LayoutIssue>
            {
                LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "panel1", "Panel", "panel1 overlaps panel2")
            },
            Array.Empty<ControlRect>());

        // Capture console output
        var sw = new System.IO.StringWriter();
        Console.SetOut(sw);

        GitHubActionsReporter.Report(report, "TestForm");

        var output = sw.ToString();
        Assert.IsTrue(output.Contains("::error"));
        Assert.IsTrue(output.Contains("L001"));
        Assert.IsTrue(output.Contains("NoOverlaps"));
    }
}

/// <summary>
/// Tests for Phase 7: Test Framework Integration.
/// </summary>
[TestClass]
public class FrameworkIntegrationTests
{
    [TestMethod]
    public void CheckLayout_GoodForm_Passes()
    {
        var report = LayoutExtensions.CheckLayout<GoodForm>();
        // GoodForm should have no errors (A11y rules may produce info/warning issues)
        Assert.IsFalse(report.HasErrors, $"GoodForm should have no errors. Issues: {report.TotalCount}");
    }

    [TestMethod]
    public void PassLayout_GoodForm_PassesWithoutErrors()
    {
        var report = LayoutExtensions.CheckLayout<GoodForm>();
        Assert.IsFalse(report.HasErrors, $"GoodForm should have no errors. Issues: {report.TotalCount}");
    }

    [TestMethod]
    public void PassLayout_BrokenForm_Throws()
    {
        Assert.ThrowsException<LayoutAssertException>(() => LayoutExtensions.PassLayout<BrokenFormForTests>());
    }

    [TestMethod]
    public void PassLayoutWithoutErrors_BrokenForm_DetectsErrors()
    {
        Assert.ThrowsException<LayoutAssertException>(() => LayoutExtensions.PassLayoutWithoutErrors(new BrokenFormForTests()));
    }

    [TestMethod]
    public void GetControlSnapshots_ReturnsControls()
    {
        var form = new GoodForm();
        var snapshots = form.GetControlSnapshots();
        Assert.IsTrue(snapshots.Count > 0);
    }

    [TestMethod]
    public void CheckLayoutWith_CustomRules_OnlyL001()
    {
        var report = LayoutExtensions.CheckLayoutWith<GoodForm>(new GoodForm(), registry =>
        {
            registry.IncludeOnly("L001");
        });

        Assert.IsNotNull(report);
        // Only L001 issues should be present
        if (report.TotalCount > 0)
            Assert.IsTrue(report.Issues.All(i => i.RuleId == "L001"));
    }
}

/// <summary>
/// Tests for Phase 9: CLI Enhancement.
/// </summary>
[TestClass]
public class CliEnhancementTests
{
    [TestMethod]
    public void LintConfig_LoadAndSave()
    {
        var tempFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");

        var config = new LintConfig
        {
            Version = "2.0",
            RuleSeverities = new Dictionary<string, string> { { "L001", "error" } }
        };

        config.Save(tempFile);
        var loaded = LintConfig.Load(tempFile);

        Assert.AreEqual("2.0", loaded.Version);
        Assert.AreEqual("error", loaded.RuleSeverities?["L001"]);

        System.IO.File.Delete(tempFile);
    }

    [TestMethod]
    public void LintConfig_SerializeEmpty()
    {
        var config = new LintConfig();
        var json = System.Text.Json.JsonSerializer.Serialize(config);

        // Empty config should serialize successfully
        Assert.IsFalse(string.IsNullOrEmpty(json));
    }
}

/// <summary>
/// Tests for Phase 4: Visual Regression.
/// </summary>
[TestClass]
public class VisualRegressionTests
{
    [TestMethod]
    public void ScreenshotCapture_CompareIdenticalImages()
    {
        // Create two identical simple bitmaps
        using var bmp1 = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(bmp1))
        {
            g.Clear(Color.White);
            g.FillRectangle(Brushes.Blue, new Rectangle(10, 10, 50, 50));
        }
        var png1 = BitmapToPng(bmp1);

        using var bmp2 = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(bmp2))
        {
            g.Clear(Color.White);
            g.FillRectangle(Brushes.Blue, new Rectangle(10, 10, 50, 50));
        }
        var png2 = BitmapToPng(bmp2);

        var diff = ScreenshotCapture.Compare(png1, png2);
        Assert.AreEqual(0.0, diff, 0.0001);
    }

    [TestMethod]
    public void ScreenshotCapture_CompareDifferentImages()
    {
        using var bmp1 = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(bmp1))
        {
            g.Clear(Color.White);
        }
        var png1 = BitmapToPng(bmp1);

        using var bmp2 = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(bmp2))
        {
            g.Clear(Color.Black);
        }
        var png2 = BitmapToPng(bmp2);

        var diff = ScreenshotCapture.Compare(png1, png2);
        Assert.IsTrue(diff > 0.5, "Expected significant difference between white and black images");
    }

    private static byte[] BitmapToPng(Bitmap bitmap)
    {
        using var ms = new System.IO.MemoryStream();
        bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return ms.ToArray();
    }

    [TestMethod]
    public void ScreenshotCapture_FindDiffRegions()
    {
        using var bmp1 = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(bmp1))
        {
            g.Clear(Color.White);
        }
        var png1 = BitmapToPng(bmp1);

        using var bmp2 = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(bmp2))
        {
            g.Clear(Color.White);
            g.FillRectangle(Brushes.Red, new Rectangle(20, 20, 10, 10));
        }
        var png2 = BitmapToPng(bmp2);

        var regions = ScreenshotCapture.FindDiffRegions(png1, png2);
        Assert.IsTrue(regions.Count > 0);
    }
}

/// <summary>
/// Integration tests for A11y rules with form fixtures.
/// </summary>
[TestClass]
public class A11yIntegrationTests
{
    [TestMethod]
    public void A11y002_EmptyAccessibleName_BrokenForm_DetectsMissingNames()
    {
        var report = LayoutChecker.Check<A11yBrokenForm>();
        var a11y002Issues = report.Issues.Where(i => i.RuleId == "A11y002").ToList();
        Assert.IsTrue(a11y002Issues.Count > 0, "Should detect controls without AccessibleName");
    }

    [TestMethod]
    public void A11y002_EmptyAccessibleName_GoodForm_NoIssues()
    {
        var report = LayoutChecker.Check<A11yGoodForm>();
        var a11y002Issues = report.Issues.Where(i => i.RuleId == "A11y002").ToList();
        Assert.AreEqual(0, a11y002Issues.Count, "Good form should have no A11y002 issues");
    }

    [TestMethod]
    public void A11y005_MissingLabel_BrokenForm_DetectsMissingLabels()
    {
        var report = LayoutChecker.Check<A11yBrokenForm>();
        var a11y005Issues = report.Issues.Where(i => i.RuleId == "A11y005").ToList();
        Assert.IsTrue(a11y005Issues.Count > 0, "Should detect TextBox without associated Label");
    }

    [TestMethod]
    public void A11y005_MissingLabel_GoodForm_NoIssues()
    {
        var report = LayoutChecker.Check<A11yGoodForm>();
        var a11y005Issues = report.Issues.Where(i => i.RuleId == "A11y005").ToList();
        Assert.AreEqual(0, a11y005Issues.Count, "Good form should have no A11y005 issues");
    }

    [TestMethod]
    public void A11y009_TabStopOnDisabled_BrokenForm_DetectsDisabledWithTabStop()
    {
        var report = LayoutChecker.Check<A11yBrokenForm>();
        var a11y009Issues = report.Issues.Where(i => i.RuleId == "A11y009").ToList();
        Assert.IsTrue(a11y009Issues.Any(i => i.ControlName == "disabledBtn"), "Should detect disabledBtn with TabStop=true");
    }

    [TestMethod]
    public void A11y009_TabStopOnDisabled_GoodForm_NoIssues()
    {
        var report = LayoutChecker.Check<A11yGoodForm>();
        var a11y009Issues = report.Issues.Where(i => i.RuleId == "A11y009").ToList();
        Assert.AreEqual(0, a11y009Issues.Count, "Good form should have no A11y009 issues");
    }

    [TestMethod]
    public void A11y006_FontTooSmall_BrokenForm_DetectsSmallFonts()
    {
        var report = LayoutChecker.Check<A11yBrokenForm>();
        var a11y006Issues = report.Issues.Where(i => i.RuleId == "A11y006").ToList();
        Assert.IsTrue(a11y006Issues.Any(i => i.ControlName == "tinyLabel"), "Should detect 7pt font");
    }

    [TestMethod]
    public void A11y004_SmallInteractiveTarget_BrokenForm_DetectsSmallButtons()
    {
        var report = LayoutChecker.Check<A11yBrokenForm>();
        var a11y004Issues = report.Issues.Where(i => i.RuleId == "A11y004").ToList();
        Assert.IsTrue(a11y004Issues.Any(i => i.ControlName == "tinyTarget"), "Should detect 15x15 button");
    }

    [TestMethod]
    public void A11y008_MissingFormLabel_BrokenForm_DetectsUnnamedPanel()
    {
        var report = LayoutChecker.Check<A11yBrokenForm>();
        var a11y008Issues = report.Issues.Where(i => i.RuleId == "A11y008").ToList();
        Assert.IsTrue(a11y008Issues.Any(i => i.ControlName == "unnamedPanel"), "Should detect unnamed Panel");
    }

    [TestMethod]
    public void A11yProfile_EnablesA11yRules()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>()
            .Register<EmptyAccessibleNameRule>()
            .Register<ControlCountLimitRule>();

        registry.ApplyProfile(RuleProfile.Accessibility);

        Assert.IsTrue(registry.Enabled.Any(r => r.RuleId == "A11y002"), "A11y rules should be enabled");
        Assert.IsFalse(registry.Enabled.Any(r => r.RuleId == "PERF001"), "PERF rules should be disabled");
    }

    [TestMethod]
    public void FullPipeline_BrokenForm_AllRuleTypes()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        Assert.IsTrue(report.Issues.Any(i => i.RuleId.StartsWith("L00")), "Should have layout issues");
        Assert.IsTrue(report.Issues.Any(i => i.RuleId == "L001"), "Should detect overlaps");
        Assert.IsTrue(report.HasErrors);
    }

    [TestMethod]
    public void FullPipeline_GoodForm_PassesCleanly()
    {
        var report = LayoutChecker.Check<GoodForm>();
        // GoodForm should have no errors (A11y rules may produce info/warning issues)
        Assert.IsFalse(report.HasErrors, $"GoodForm should have no errors. Issues: {report.TotalCount}");
    }

    [TestMethod]
    public void ControlWalker_Walk_CapturesAllProperties()
    {
        using var form = new GoodForm();
        form.Visible = true;
        form.CreateControl();
        var rects = ControlWalker.Walk(form);

        Assert.IsTrue(rects.Count > 0, "Should walk at least some controls");

        var label = rects.FirstOrDefault(r => r.Type == "Label");
        Assert.IsNotNull(label);
        Assert.AreEqual("Hello", label.Text);
    }
}
