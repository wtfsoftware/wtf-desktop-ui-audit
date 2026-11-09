using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.CodeFix;
using WinFormsLayoutInspector.Headless.Rules;
using WinFormsLayoutInspector.Reporters;
using WinFormsLayoutInspector.Rules;
using WinFormsLayoutInspector.Tests.TestFixture;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Tests for remaining uncovered code paths: CLI commands, ConsoleReporter edge cases,
/// LayoutChecker async paths, and other gaps.
/// </summary>
[TestClass]
public class RemainingCoverageTests
{
    #region ConsoleReporter Edge Cases

    [TestMethod]
    public void ConsoleReporter_Report_EmptyReport_PrintsNoIssues()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "EmptyForm"));
        Assert.IsTrue(output.Contains("No issues found"));
        Assert.IsTrue(output.Contains("PASS"));
    }

    [TestMethod]
    public void ConsoleReporter_Report_WithVisualIssues_PrintsVisualSection()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create("VIS001", "EmptyArea", Severity.Warning, "form1", "Form", "Large empty region"),
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "MixedForm"));
        Assert.IsTrue(output.Contains("VISUAL ANALYSIS"));
        Assert.IsTrue(output.Contains("[VW] WARNINGS"));
        Assert.IsTrue(output.Contains("[X] ERROR"));
    }

    [TestMethod]
    public void ConsoleReporter_Report_WithFilePath_PrintsFileName()
    {
        var issue = LayoutIssue.CreateForSource(
            "WFL001", "UnparentedWidth", Severity.Error,
            "MainForm.Designer.cs", 42, "btn1", "Button", "Width set");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "TestForm"));
        Assert.IsTrue(output.Contains("MainForm.Designer.cs"));
        Assert.IsTrue(output.Contains(":42"));
    }

    [TestMethod]
    public void ConsoleReporter_Report_WithFixSuggestion_PrintsFix()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap",
            "Move btn1 to (100, 10)");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "TestForm"));
        Assert.IsTrue(output.Contains("FIX: Move btn1 to (100, 10)"));
    }

    [TestMethod]
    public void ConsoleReporter_Report_WithControls_PrintsControlTable()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 80, 25), Point.Empty, new Size(80, 25),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), controls);
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "TestForm"));
        Assert.IsTrue(output.Contains("btn1"));
        Assert.IsTrue(output.Contains("Button"));
    }

    [TestMethod]
    public void ConsoleReporter_Report_EmptyFormName_PrintsGenericTitle()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, ""));
        Assert.IsTrue(output.Contains("WinForms Layout Inspector - "));
    }

    #endregion

    #region LayoutChecker Async Edge Cases

    [TestMethod]
    public void CheckWithRulesAsync_FormInstance_ReturnsReport()
    {
        using var form = new GoodForm();
        var task = LayoutChecker.CheckWithRulesAsync(form, registry =>
        {
            registry.Register<NoOverlapsRule>();
            registry.Register<NoClippingRule>();
        }, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
    }

    [TestMethod]
    public void CheckWithRulesAsync_TypeParameter_ReturnsReport()
    {
        var task = LayoutChecker.CheckWithRulesAsync<GoodForm>(registry =>
        {
            registry.Register<NoOverlapsRule>();
            registry.Register<NoClippingRule>();
            registry.IncludeOnly("L001");
        }, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisualAsync_FormInstance_ReturnsReport()
    {
        using var form = new GoodForm();
        var config = new VisualAnalysisConfig { Enabled = true };
        var task = LayoutChecker.CheckWithVisualAsync(form, config, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
    }

    [TestMethod]
    public void CheckWithVisualAsync_TypeParameter_WithVisionLayer_ReturnsReport()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "vision"
        };
        var task = LayoutChecker.CheckWithVisualAsync<GoodForm>(config, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisualAsync_TypeParameter_WithBothLayer_ReturnsReport()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "both"
        };
        var task = LayoutChecker.CheckWithVisualAsync<GoodForm>(config, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisualAsync_FormInstance_DisabledConfig_SkipsVisual()
    {
        using var form = new GoodForm();
        var config = new VisualAnalysisConfig { Enabled = false };
        var task = LayoutChecker.CheckWithVisualAsync(form, config, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    #endregion

    #region LayoutChecker CreateConfiguredRegistry Edge Cases

    [TestMethod]
    public void CreateConfiguredRegistry_WithHeadlessAccessibilityConfig_ReturnsRegistry()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var config = new LintConfig
            {
                Headless = new HeadlessConfig
                {
                    Accessibility = new AccessibilityConfig
                    {
                        ContrastRatioAA = 3.0f,
                        ContrastRatioAAA = 5.0f,
                        MinFontSizePt = 10,
                        MinTouchTargetPx = 32
                    }
                }
            };
            config.Save(tempFile);
            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
            Assert.IsTrue(registry.All.Any());
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithAutofixConfig_ReturnsRegistry()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var config = new LintConfig
            {
                Autofix = new AutofixConfig
                {
                    Enabled = false,
                    DryRun = true
                }
            };
            config.Save(tempFile);
            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithReportingConfig_ReturnsRegistry()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var config = new LintConfig
            {
                Reporting = new ReportingConfig
                {
                    Format = "html",
                    OutputFile = "report.html"
                }
            };
            config.Save(tempFile);
            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithScreenshotConfig_ReturnsRegistry()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var config = new LintConfig
            {
                Headless = new HeadlessConfig
                {
                    Screenshot = new ScreenshotConfig
                    {
                        BaselineDir = "custom-baselines",
                        DefaultTolerance = 0.05,
                        CaptureOnFail = false
                    }
                }
            };
            config.Save(tempFile);
            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithControlsConfig_ReturnsRegistry()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var config = new LintConfig
            {
                Headless = new HeadlessConfig
                {
                    Controls = new ControlsConfig
                    {
                        MaxControlCount = 200,
                        MaxDepth = 15
                    }
                }
            };
            config.Save(tempFile);
            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithAllConfigSections_ReturnsRegistry()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var config = new LintConfig
            {
                Version = "2.0",
                RuleSeverities = new Dictionary<string, string> { { "L001", "error" }, { "A11y001", "warning" } },
                Headless = new HeadlessConfig
                {
                    GapThreshold = 50,
                    StartupDelayMs = 300,
                    TimeoutSeconds = 60,
                    Controls = new ControlsConfig { MaxControlCount = 150, MaxDepth = 10 },
                    Accessibility = new AccessibilityConfig { ContrastRatioAA = 4.5f, MinFontSizePt = 9 },
                    Screenshot = new ScreenshotConfig { BaselineDir = "baselines", DefaultTolerance = 0.02 }
                },
                Ignores = new IgnoreConfig
                {
                    ControlNames = new List<string> { "pictureBox1", "lblDebug" },
                    ControlTypes = new List<string> { "PictureBox" }
                },
                Reporting = new ReportingConfig
                {
                    Format = "json",
                    OutputFile = "output.json",
                    Sarif = new SarifReportingConfig { Enabled = false, OutputFile = "report.sarif" },
                    JUnit = new JUnitReportingConfig { Enabled = true, OutputFile = "test-results.xml" },
                    GitHubActions = new GitHubActionsReportingConfig { Enabled = true, AnnotationMode = "error" }
                },
                Autofix = new AutofixConfig
                {
                    Enabled = true,
                    IncludeRules = new List<string> { "L001", "L002" },
                    DryRun = false
                },
                Profiles = new Dictionary<string, ProfileConfig>
                {
                    { "strict", new ProfileConfig { SeverityOverride = "error", IncludeRules = new List<string> { "L*" } } },
                    { "relaxed", new ProfileConfig { SeverityOverride = "warning", ExcludeRules = new List<string> { "PERF*" } } }
                },
                Visual = new VisualAnalysisConfig
                {
                    Enabled = true,
                    Layer = "heuristic",
                    Heuristic = new HeuristicConfig { EmptyAreaRatio = 0.1, AlignmentStdDevThreshold = 15.0 },
                    Vision = new VisionConfig { Backend = "external", Endpoint = "http://localhost:8080", Model = "llama3" }
                }
            };
            config.Save(tempFile);
            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
            Assert.IsTrue(registry.All.Any());
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    #endregion

    #region VisualAnalysisConfig Edge Cases

    [TestMethod]
    public void VisionConfig_Validate_WithGroundingEnabled_NoEndpoint_ReturnsError()
    {
        var config = new VisionConfig
        {
            Grounding = new VisionGroundingConfig { Enabled = true },
            Qa = new VisionQaConfig { Enabled = false }
        };
        var errors = config.Validate();
        Assert.IsTrue(errors.Any(e => e.Contains("Grounding endpoint")));
    }

    [TestMethod]
    public void VisionConfig_Validate_WithQaEnabled_NoEndpoint_ReturnsError()
    {
        var config = new VisionConfig
        {
            Grounding = new VisionGroundingConfig { Enabled = false },
            Qa = new VisionQaConfig { Enabled = true }
        };
        var errors = config.Validate();
        Assert.IsTrue(errors.Any(e => e.Contains("Qa endpoint")));
    }

    [TestMethod]
    public void VisionConfig_Validate_TooShortTimeout_ReturnsError()
    {
        var config = new VisionConfig { TimeoutSeconds = 0 };
        var errors = config.Validate();
        Assert.IsTrue(errors.Any(e => e.Contains("TimeoutSeconds must be at least 1")));
    }

    [TestMethod]
    public void VisionConfig_Validate_TooLongTimeout_ReturnsWarning()
    {
        var config = new VisionConfig { TimeoutSeconds = 301 };
        var errors = config.Validate();
        Assert.IsTrue(errors.Any(e => e.Contains("exceeds 300 seconds")));
    }

    [TestMethod]
    public void VisionConfig_Validate_Valid_ReturnsEmpty()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://localhost:8080",
            Model = "test-model",
            TimeoutSeconds = 30,
            Grounding = new VisionGroundingConfig { Enabled = false },
            Qa = new VisionQaConfig { Enabled = false }
        };
        var errors = config.Validate();
        Assert.AreEqual(0, errors.Count);
    }

    [TestMethod]
    public void VisionConfig_GetGroundingEndpoint_UsesGroundingEndpoint()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://default/v1",
            Grounding = new VisionGroundingConfig { Endpoint = "http://grounding/v1" }
        };
        Assert.AreEqual("http://grounding/v1", config.GetGroundingEndpoint());
    }

    [TestMethod]
    public void VisionConfig_GetGroundingEndpoint_FallsBackToEndpoint()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://default/v1",
            Grounding = new VisionGroundingConfig { Endpoint = null }
        };
        Assert.AreEqual("http://default/v1", config.GetGroundingEndpoint());
    }

    [TestMethod]
    public void VisionConfig_GetQaEndpoint_UsesQaEndpoint()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://default/v1",
            Qa = new VisionQaConfig { Endpoint = "http://qa/v1" }
        };
        Assert.AreEqual("http://qa/v1", config.GetQaEndpoint());
    }

    [TestMethod]
    public void VisionConfig_GetQaSystemPrompt_UsesQaSystemPrompt()
    {
        var config = new VisionConfig
        {
            SystemPrompt = "default prompt",
            Qa = new VisionQaConfig { SystemPrompt = "qa prompt" }
        };
        Assert.AreEqual("qa prompt", config.GetQaSystemPrompt());
    }

    [TestMethod]
    public void VisionConfig_GetQaSystemPrompt_FallsBackToSystemPrompt()
    {
        var config = new VisionConfig
        {
            SystemPrompt = "default prompt",
            Qa = new VisionQaConfig { SystemPrompt = null }
        };
        Assert.AreEqual("default prompt", config.GetQaSystemPrompt());
    }

    #endregion

    #region HeuristicConfig Edge Cases

    [TestMethod]
    public void HeuristicConfig_DefaultValues_AreReasonable()
    {
        var config = new HeuristicConfig();
        Assert.AreEqual(0.05, config.EmptyAreaRatio);
        Assert.AreEqual(5, config.TextOverflowTolerance);
        Assert.AreEqual(10.0, config.AlignmentStdDevThreshold);
        Assert.AreEqual(0.6, config.ColorSaturationThreshold);
        Assert.AreEqual(0.15, config.MinVisualDensity);
        Assert.AreEqual(20, config.EdgeLowThreshold);
        Assert.AreEqual(100, config.EdgeHighThreshold);
        Assert.AreEqual(15.0, config.RegionGrowingThreshold);
        Assert.AreEqual(0.005, config.ClippingMinAreaRatio);
    }

    #endregion

    #region VisualAnalysisConfig Edge Cases

    [TestMethod]
    public void VisualAnalysisConfig_DefaultValues_AreReasonable()
    {
        var config = new VisualAnalysisConfig();
        Assert.IsTrue(config.Enabled);
        Assert.AreEqual("heuristic", config.Layer);
        Assert.IsTrue(config.AutoCapture);
    }

    [TestMethod]
    public void VisualAnalysisConfig_WithAllOptions_SetCorrectly()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = false,
            Layer = "vision",
            AutoCapture = false,
            Heuristic = new HeuristicConfig { EmptyAreaRatio = 0.1 },
            Vision = new VisionConfig { Backend = "external", Endpoint = "http://localhost:8080" },
            Ignores = new VisualAnalysis.IgnoreConfig { ControlNames = new List<string> { "btn1" } }
        };
        Assert.IsFalse(config.Enabled);
        Assert.AreEqual("vision", config.Layer);
        Assert.IsFalse(config.AutoCapture);
        Assert.IsNotNull(config.Heuristic);
        Assert.IsNotNull(config.Vision);
        Assert.IsNotNull(config.Ignores);
    }

    #endregion

    #region VisualAnalysisResult Edge Cases

    [TestMethod]
    public void VisualAnalysisResult_Add_NullIssue_DoesNotAdd()
    {
        var result = new VisualAnalysisResult();
        result.Add(null!);
        Assert.AreEqual(0, result.TotalCount);
    }

    [TestMethod]
    public void VisualAnalysisResult_AddRange_NullEnumerable_DoesNotThrow()
    {
        var result = new VisualAnalysisResult();
        result.AddRange(null!);
        Assert.AreEqual(0, result.TotalCount);
    }

    [TestMethod]
    public void VisualAnalysisResult_ToSummary_ReturnsCorrectStructure()
    {
        var result = new VisualAnalysisResult();
        result.Add(VisualIssue.Create("VIS001", "EmptyArea", Severity.Warning, "Empty region", "form1", "Form"));
        result.Add(VisualIssue.Create("VIS002", "Clipping", Severity.Error, "Clipped", "btn1", "Button"));
        result.Add(VisualIssue.Create("VIS003", "Misalignment", Severity.Info, "Misaligned", "lbl1", "Label"));

        var summary = result.ToSummary();
        Assert.AreEqual(3, summary["total"]);
        Assert.AreEqual(1, summary["errors"]);
        Assert.AreEqual(1, summary["warnings"]);
        Assert.AreEqual(1, summary["info"]);
        Assert.IsNotNull(summary["ruleBreakdown"]);
    }

    #endregion

    #region AutofixResult Edge Cases

    [TestMethod]
    public void AutofixResult_NoChange_ReturnsCorrectValues()
    {
        var result = AutofixResult.NoChange();
        Assert.IsFalse(result.Applied);
        Assert.IsNull(result.NewSource);
        Assert.IsNull(result.Description);
        Assert.IsFalse(result.RequiresReview);
    }

    [TestMethod]
    public void AutofixResult_AppliedFix_SetsAllFields()
    {
        var result = AutofixResult.AppliedFix("Fixed overlap", "new source code");
        Assert.IsTrue(result.Applied);
        Assert.AreEqual("new source code", result.NewSource);
        Assert.AreEqual("Fixed overlap", result.Description);
        Assert.IsFalse(result.RequiresReview);
    }

    [TestMethod]
    public void AutofixResult_AppliedFix_WithReviewFlag()
    {
        var result = new AutofixResult(true, "new source code", "Fixed overlap", requiresReview: true);
        Assert.IsTrue(result.Applied);
        Assert.IsTrue(result.RequiresReview);
    }

    [TestMethod]
    public void AutofixResult_Constructor_SetsAllFields()
    {
        var result = new AutofixResult(true, "new source", "Fixed", true);
        Assert.IsTrue(result.Applied);
        Assert.AreEqual("new source", result.NewSource);
        Assert.AreEqual("Fixed", result.Description);
        Assert.IsTrue(result.RequiresReview);
    }

    #endregion

    #region LayoutExtensions Edge Cases

    [TestMethod]
    public void PassLayout_WithWarnings_ThrowsLayoutAssertException()
    {
        // Create a form with overlapping controls to trigger warnings
        using var form = new Form();
        form.Controls.Add(new Button { Name = "btn1", Bounds = new Rectangle(0, 0, 100, 30) });
        form.Controls.Add(new Button { Name = "btn2", Bounds = new Rectangle(50, 0, 100, 30) });

        var report = LayoutChecker.Check(form);
        // PassLayout should throw if there are warnings
        Assert.ThrowsException<LayoutAssertException>(() => report.AssertPass());
    }

    [TestMethod]
    public void PassLayout_WithError_ThrowsLayoutAssertException()
    {
        using var form = new Form();
        form.Controls.Add(new Button { Name = "btn1", Bounds = new Rectangle(0, 0, 100, 30) });
        form.Controls.Add(new Button { Name = "btn2", Bounds = new Rectangle(50, 0, 100, 30) });

        var report = LayoutChecker.Check(form);
        Assert.ThrowsException<LayoutAssertException>(() => report.AssertPass());
    }

    [TestMethod]
    public void PassLayoutT_WithGoodForm_DoesNotThrow()
    {
        var report = LayoutChecker.Check<GoodForm>();
        // GoodForm should pass (no errors)
        report.AssertPass();
    }

    [TestMethod]
    public void CheckLayout_WithGoodForm_ReturnsReport()
    {
        using var form = new GoodForm();
        var report = form.CheckLayout();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckLayoutT_WithGoodForm_ReturnsReport()
    {
        var report = LayoutChecker.Check<GoodForm>();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void PassLayoutT_WithBrokenForm_Throws()
    {
        Assert.ThrowsException<LayoutAssertException>(() => LayoutChecker.Check<BrokenFormForTests>().AssertPass());
    }

    #endregion

    #region ScreenshotCapture Edge Cases

    [TestMethod]
    public void ScreenshotCapture_Save_CreatesFile()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"screenshot_{Guid.NewGuid()}.png");
        try
        {
            var png = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
            ScreenshotCapture.Save(png, tempFile);
            Assert.IsTrue(File.Exists(tempFile));
            var read = File.ReadAllBytes(tempFile);
            CollectionAssert.AreEqual(png, read);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void ScreenshotCapture_Save_CreatesDirectory()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"screenshot_dir_{Guid.NewGuid()}");
        var tempFile = Path.Combine(tempDir, "subdir", "test.png");
        try
        {
            var png = new byte[] { 0x89, 0x50, 0x4E, 0x47 };
            ScreenshotCapture.Save(png, tempFile);
            Assert.IsTrue(File.Exists(tempFile));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void ScreenshotCapture_Compare_DifferentSizes_ReturnsOne()
    {
        using var bmp1 = new Bitmap(100, 100);
        using var bmp2 = new Bitmap(200, 200);
        var png1 = BitmapToPng(bmp1);
        var png2 = BitmapToPng(bmp2);
        var diff = ScreenshotCapture.Compare(png1, png2);
        Assert.AreEqual(1.0, diff);
    }

    [TestMethod]
    public void ScreenshotCapture_FindDiffRegions_IdentialImages_ReturnsEmpty()
    {
        using var bmp1 = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(bmp1)) g.Clear(Color.White);
        var png1 = BitmapToPng(bmp1);
        var png2 = BitmapToPng(bmp1);
        var regions = ScreenshotCapture.FindDiffRegions(png1, png2);
        Assert.AreEqual(0, regions.Count);
    }

    [TestMethod]
    public void ScreenshotCapture_FindDiffRegions_MultipleRegions_ReturnsMultiple()
    {
        using var bmp1 = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(bmp1)) g.Clear(Color.White);
        using var bmp2 = new Bitmap(100, 100);
        using (var g = Graphics.FromImage(bmp2))
        {
            g.Clear(Color.White);
            g.FillRectangle(Brushes.Red, new Rectangle(10, 10, 10, 10));
            g.FillRectangle(Brushes.Blue, new Rectangle(50, 50, 10, 10));
        }
        var png1 = BitmapToPng(bmp1);
        var png2 = BitmapToPng(bmp2);
        var regions = ScreenshotCapture.FindDiffRegions(png1, png2);
        Assert.IsTrue(regions.Count >= 2);
    }

    private static byte[] BitmapToPng(Bitmap bitmap)
    {
        using var ms = new System.IO.MemoryStream();
        bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return ms.ToArray();
    }

    #endregion

    #region ControlWalker Edge Cases

    [TestMethod]
    public void Walk_ControlWithNullName_FallbackToTypeName()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = null! });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(1, rects.Count);
        Assert.AreEqual("Button", rects[0].Name);
    }

    [TestMethod]
    public void Walk_ControlWithEmptyName_FallbackToTypeName()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "" });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(1, rects.Count);
        Assert.AreEqual("Button", rects[0].Name);
    }

    [TestMethod]
    public void Walk_ControlWithNullParentName_FallbackToTypeName()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Name = null!;
            form.Controls.Add(new Button { Name = "btn1" });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(1, rects.Count);
        Assert.AreEqual("Form", rects[0].ParentType);
    }

    #endregion

    #region RuleContext Edge Cases

    [TestMethod]
    public void RuleContext_SetExtensionAndGetExtension()
    {
        var controls = new List<ControlRect>();
        var registry = new RuleRegistry();
        var context = new RuleContext(controls, new Size(800, 600), 96f, 96f, 100, registry);
        context.SetExtension("testKey", "testValue");
        var value = context.GetExtension<string>("testKey");
        Assert.AreEqual("testValue", value);
    }

    [TestMethod]
    public void RuleContext_GetExtension_UnknownKey_ReturnsNull()
    {
        var controls = new List<ControlRect>();
        var registry = new RuleRegistry();
        var context = new RuleContext(controls, new Size(800, 600), 96f, 96f, 100, registry);
        var value = context.GetExtension<string>("unknownKey");
        Assert.IsNull(value);
    }

    [TestMethod]
    public void RuleContext_GetExtension_DifferentTypes()
    {
        var controls = new List<ControlRect>();
        var registry = new RuleRegistry();
        var context = new RuleContext(controls, new Size(800, 600), 96f, 96f, 100, registry);
        context.SetExtension("intKey", 42);
        context.SetExtension("boolKey", true);
        context.SetExtension("objKey", new { Name = "test" });
        Assert.AreEqual(42, context.GetExtension<int>("intKey"));
        Assert.AreEqual(true, context.GetExtension<bool>("boolKey"));
        Assert.IsNotNull(context.GetExtension<object>("objKey"));
    }

    #endregion

    #region RuleFilter Edge Cases

    [TestMethod]
    public void RuleFilter_ApplyFilter_IncludePattern_Matches()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();
        registry.Register<NoGapsRule>();
        registry.IncludeOnly("L001");
        Assert.AreEqual(1, registry.Enabled.Count());
        Assert.AreEqual("L001", registry.Enabled.First().RuleId);
    }

    [TestMethod]
    public void RuleFilter_ApplyFilter_ExcludePattern_Matches()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();
        registry.Register<NoGapsRule>();
        registry.ExcludeRules("L001");
        Assert.AreEqual(2, registry.Enabled.Count());
        Assert.IsFalse(registry.Enabled.Any(r => r.RuleId == "L001"));
    }

    [TestMethod]
    public void RuleFilter_ApplyFilter_NonExistentPattern_NoChange()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.IncludeOnly("NONEXISTENT");
        Assert.AreEqual(0, registry.Enabled.Count());
    }

    #endregion

    #region RuleProfile Edge Cases

    [TestMethod]
    public void RuleProfile_Strict_SetsAllToError()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<NoClippingRule>();
        registry.ApplyProfile(RuleProfile.Strict);
        Assert.IsTrue(registry.All.All(r => r.OverrideSeverity == Severity.Error));
    }

    [TestMethod]
    public void RuleProfile_Relaxed_DemotesSomeToWarning()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<AutoSizeCorrectRule>();
        registry.ApplyProfile(RuleProfile.Relaxed);
        Assert.IsTrue(registry.All.Any(r => r.OverrideSeverity == Severity.Warning));
    }

    [TestMethod]
    public void RuleProfile_Accessibility_EnablesA11yRules()
    {
        var registry = new RuleRegistry();
        registry.Register<NoOverlapsRule>();
        registry.Register<EmptyAccessibleNameRule>();
        registry.ApplyProfile(RuleProfile.Accessibility);
        Assert.IsTrue(registry.Enabled.Any(r => r.RuleId.StartsWith("A11y")));
    }

    #endregion

    #region Severity Edge Cases

    [TestMethod]
    public void Severity_Info_DoesNotFailAssertPass()
    {
        var issue = LayoutIssue.Create("L006", "AutoSizeCorrect", Severity.Info);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.IsTrue(report.IsPass);
        report.AssertPass(); // Should not throw
    }

    [TestMethod]
    public void Severity_Warning_FailsAssertPass()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.IsFalse(report.IsPass);
        Assert.ThrowsException<LayoutAssertException>(() => report.AssertPass());
    }

    [TestMethod]
    public void Severity_Error_FailsAssertPass()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.IsFalse(report.IsPass);
        Assert.ThrowsException<LayoutAssertException>(() => report.AssertPass());
    }

    #endregion

    #region LintConfig Edge Cases

    [TestMethod]
    public void LintConfig_Serialize_WithNullProperties_SerializesCorrectly()
    {
        var config = new LintConfig { Version = "2.0" };
        var json = LintConfig.Serialize(System.Text.Json.JsonSerializer.Serialize(config));
        Assert.AreEqual("2.0", json.Version);
    }

    [TestMethod]
    public void LintConfig_Discover_ReturnsNull_WhenNoConfigInTree()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"discover_test_{Guid.NewGuid()}");
        try
        {
            Directory.CreateDirectory(tempDir);
            var found = LintConfig.Discover(tempDir);
            Assert.IsNull(found);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void LintConfig_Discover_FindsConfigInParentDir()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"discover_parent_{Guid.NewGuid()}");
        var subDir = Path.Combine(tempDir, "sub");
        try
        {
            Directory.CreateDirectory(subDir);
            var configPath = Path.Combine(tempDir, ".winformslint.json");
            var config = new LintConfig { Version = "2.0" };
            config.Save(configPath);
            var found = LintConfig.Discover(subDir);
            Assert.AreEqual(configPath, found);
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void LintConfig_IgnoreConfig_ShouldIgnore_CaseInsensitive()
    {
        var config = new IgnoreConfig
        {
            ControlNames = new List<string> { "btnSubmit" }
        };
        Assert.IsTrue(config.ShouldIgnore("BTNSUBMIT", "Button"));
        Assert.IsTrue(config.ShouldIgnore("btnsubmit", "Button"));
    }

    [TestMethod]
    public void LintConfig_IgnoreConfig_ShouldIgnore_BothNameAndTypeMatch()
    {
        var config = new IgnoreConfig
        {
            ControlNames = new List<string> { "pictureBox1" },
            ControlTypes = new List<string> { "PictureBox" }
        };
        Assert.IsTrue(config.ShouldIgnore("pictureBox1", "PictureBox"));
    }

    [TestMethod]
    public void LintConfig_IgnoreConfig_ShouldIgnore_NameMatch_IgnoresType()
    {
        var config = new IgnoreConfig
        {
            ControlNames = new List<string> { "btnSubmit" }
        };
        Assert.IsTrue(config.ShouldIgnore("btnSubmit", "Label"));
    }

    [TestMethod]
    public void LintConfig_IgnoreConfig_ShouldIgnore_TypeMatch_IgnoresName()
    {
        var config = new IgnoreConfig
        {
            ControlTypes = new List<string> { "PictureBox" }
        };
        Assert.IsTrue(config.ShouldIgnore("anyName", "PictureBox"));
    }

    #endregion

    #region ScreenshotImage Edge Cases

    [TestMethod]
    public void ScreenshotImage_FromBytes_ValidPng_ReturnsImage()
    {
        using var bmp = new Bitmap(10, 10);
        using (var g = Graphics.FromImage(bmp)) g.Clear(Color.White);
        var png = BitmapToPng(bmp);
        var image = ScreenshotImage.FromBytes(png);
        Assert.AreEqual(10, image.Width);
        Assert.AreEqual(10, image.Height);
    }

    [TestMethod]
    public void ScreenshotImage_FromBytes_EmptyArray_Throws()
    {
        Assert.ThrowsException<ArgumentException>(() => ScreenshotImage.FromBytes(Array.Empty<byte>()));
    }

    [TestMethod]
    public void ScreenshotImage_GetPixel_ReturnsCorrectColor()
    {
        using var bmp = new Bitmap(10, 10);
        using (var g = Graphics.FromImage(bmp)) g.Clear(Color.Red);
        var png = BitmapToPng(bmp);
        var image = ScreenshotImage.FromBytes(png);
        var color = image.GetPixel(5, 5);
        Assert.AreEqual(Color.Red.R, color.R);
        Assert.AreEqual(Color.Red.G, color.G);
        Assert.AreEqual(Color.Red.B, color.B);
    }

    [TestMethod]
    public void ScreenshotImage_GetPixel_OutOfBounds_Throws()
    {
        using var bmp = new Bitmap(10, 10);
        using (var g = Graphics.FromImage(bmp)) g.Clear(Color.White);
        var png = BitmapToPng(bmp);
        var image = ScreenshotImage.FromBytes(png);
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => image.GetPixel(10, 5));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => image.GetPixel(5, 10));
    }

    [TestMethod]
    public void ScreenshotImage_ToByteArray_ReturnsPng()
    {
        using var bmp = new Bitmap(10, 10);
        using (var g = Graphics.FromImage(bmp)) g.Clear(Color.White);
        var png = BitmapToPng(bmp);
        var image = ScreenshotImage.FromBytes(png);
        var result = image.ToPngBytes();
        Assert.IsTrue(result.Length > 0);
    }

    [TestMethod]
    public void ScreenshotImage_Dispose_CalledMultipleTimes_DoesNotThrow()
    {
        using var bmp = new Bitmap(10, 10);
        using (var g = Graphics.FromImage(bmp)) g.Clear(Color.White);
        var png = BitmapToPng(bmp);
        var image = ScreenshotImage.FromBytes(png);
        image.Dispose();
        image.Dispose(); // Should not throw
    }

    #endregion

    #region VisionBackendException Edge Cases

    [TestMethod]
    public void VisionBackendException_DefaultConstructor_SetsMessage()
    {
        var ex = new VisionBackendException("Test error");
        Assert.AreEqual("Test error", ex.Message);
    }

    [TestMethod]
    public void VisionBackendException_WithInnerException_SetsInner()
    {
        var inner = new InvalidOperationException("Inner");
        var ex = new VisionBackendException("Outer", inner);
        Assert.AreEqual("Outer", ex.Message);
        Assert.AreSame(inner, ex.InnerException);
    }

    #endregion

    #region VisionAnalyzeOptions Edge Cases

    [TestMethod]
    public void VisionAnalyzeOptions_DefaultValues()
    {
        var options = new VisionAnalyzeOptions();
        Assert.IsNull(options.Question);
        Assert.IsNull(options.Backend);
        Assert.AreEqual(30, options.TimeoutSeconds);
    }

    [TestMethod]
    public void VisionAnalyzeOptions_SetProperties()
    {
        var options = new VisionAnalyzeOptions
        {
            Question = "Are there overlaps?",
            Backend = "ollama",
            TimeoutSeconds = 60
        };
        Assert.AreEqual("Are there overlaps?", options.Question);
        Assert.AreEqual("ollama", options.Backend);
        Assert.AreEqual(60, options.TimeoutSeconds);
    }

    #endregion

    #region UiElement Edge Cases

    [TestMethod]
    public void UiElement_DefaultValues()
    {
        var element = new UiElement();
        Assert.AreEqual("", element.Label);
        Assert.AreEqual(0, element.X1);
        Assert.AreEqual(0, element.Y1);
        Assert.AreEqual(0, element.X2);
        Assert.AreEqual(0, element.Y2);
        Assert.AreEqual(0f, element.Confidence);
        Assert.AreEqual(0, element.XCenter);
        Assert.AreEqual(0, element.YCenter);
        Assert.AreEqual(0, element.Width);
        Assert.AreEqual(0, element.Height);
        Assert.AreEqual(0, element.Area);
    }

    [TestMethod]
    public void UiElement_ComputedProperties_Correct()
    {
        var element = new UiElement
        {
            X1 = 10, Y1 = 20, X2 = 110, Y2 = 70
        };
        Assert.AreEqual(100, element.Width);
        Assert.AreEqual(50, element.Height);
        Assert.AreEqual(5000, element.Area);
        Assert.AreEqual(60, element.XCenter);
        Assert.AreEqual(45, element.YCenter);
    }

    #endregion

    #region IVisionBackend Edge Cases

    [TestMethod]
    public void VisionAnalysisResult_ParseBoxesFromJson_EmptyArray_ReturnsEmpty()
    {
        var result = VisionAnalysisResult.ParseBoxesFromJson("[]");
        Assert.AreEqual(0, result.Elements.Count);
        Assert.IsFalse(result.HasGrounding);
    }

    [TestMethod]
    public void VisionAnalysisResult_ParseBoxesFromJson_InvalidJson_ReturnsEmpty()
    {
        var result = VisionAnalysisResult.ParseBoxesFromJson("not json");
        Assert.AreEqual(0, result.Elements.Count);
    }

    [TestMethod]
    public void VisionAnalysisResult_ParseBoxesFromJson_ValidJson_ReturnsElements()
    {
        var json = @"[{""label"":""Button"",""x1"":10,""y1"":20,""x2"":80,""y2"":45,""confidence"":0.95}]";
        var result = VisionAnalysisResult.ParseBoxesFromJson(json);
        Assert.AreEqual(1, result.Elements.Count);
        Assert.IsTrue(result.HasGrounding);
    }

    #endregion

    #region Helper Methods

    private static string CaptureOutput(Action action)
    {
        var sw = new System.IO.StringWriter();
        var original = Console.Out;
        try
        {
            Console.SetOut(sw);
            action();
            return sw.ToString();
        }
        finally
        {
            Console.SetOut(original);
        }
    }

    private static T RunInStaThread<T>(Func<T> func)
    {
        var result = default(T);
        var exception = default(Exception);
        var t = new Thread(() =>
        {
            try { result = func(); }
            catch (Exception ex) { exception = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (exception != null) throw exception;
        return result!;
    }

    #endregion
}
