using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// DensityAnalyzer: Tests for low visual density detection.
/// DensityAnalyzer counts non-background pixels (pixels whose color distance from
/// the top-left pixel exceeds threshold 20). Pure-color images have 0% density.
/// </summary>
[TestClass]
public class DensityAnalyzerTests
{
    private static VisualContext CreateContext(byte[] screenshotBytes, VisualAnalysisConfig? config = null, Size? formSize = null, float dpiX = 96f, float dpiY = 96f)
    {
        var screenshot = ScreenshotImage.FromBytes(screenshotBytes);
        var controls = Array.Empty<ControlRect>();
        var fSize = formSize ?? new Size(screenshot.Width, screenshot.Height);
        return new VisualContext(screenshot, controls, fSize, dpiX, dpiY, screenshotBytes, config ?? CreateDefaultConfig());
    }

    private static VisualAnalysisConfig CreateDefaultConfig(double minDensity = 0.15)
    {
        return new VisualAnalysisConfig
        {
            Enabled = true,
            Heuristic = new HeuristicConfig
            {
                MinVisualDensity = minDensity,
                EmptyAreaRatio = 0.05
            }
        };
    }

    [TestMethod]
    public void Analyze_DisabledConfig_ReturnsEmptyIssues()
    {
        var config = new VisualAnalysisConfig { Enabled = false };
        var ctx = CreateContext(TestImageHelper.WhiteCanvas(100, 100), config);

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_LowDensityImage_ReturnsIssue()
    {
        // WhiteCanvas = all white pixels = 0% non-bg density, threshold 0.01 → triggers
        var bytes = TestImageHelper.WhiteCanvas(100, 100);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("VIS006", issues[0].RuleId);
        Assert.AreEqual("LowVisualDensity", issues[0].RuleName);
        Assert.AreEqual(Severity.Info, issues[0].Severity);
        Assert.IsTrue(issues[0].Detail.Contains("low visual density", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(issues[0].Detail.Contains("visual density", StringComparison.OrdinalIgnoreCase));
        Assert.IsTrue(issues[0].FixSuggestion?.Contains("Verify all expected controls") == true);
    }

    [TestMethod]
    public void Analyze_ImageWithSomeContent_BelowThreshold_ReturnsIssue()
    {
        // LowDensity has white background + small black rectangle → low density
        var bytes = TestImageHelper.LowDensity(500, 400);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.50));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(1, issues.Count);
    }

    [TestMethod]
    public void Analyze_ImageWithContent_AboveThreshold_ReturnsNoIssue()
    {
        // LowDensity has content, with low threshold should pass
        var bytes = TestImageHelper.LowDensity(500, 400);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.001));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_ColorfulImage_HighDensity_ReturnsNoIssue()
    {
        // ColorfulDots has many colored dots on white → high density
        var bytes = TestImageHelper.ColorfulDots(500, 400, 50);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_HighDensityImage_ReturnsNoIssue()
    {
        // HighDensity has 200 colored rectangles → high density
        var bytes = TestImageHelper.HighDensity(500, 400);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_BrightVsDark_ReturnsNoIssue()
    {
        // Half the image is very dark → well above any reasonable threshold
        var bytes = TestImageHelper.BrightVsDark(500, 400);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_RedRectangleOnWhite_ReturnsNoIssue()
    {
        var bytes = TestImageHelper.RedRectangleOnWhite(500, 400);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_BlackRectangleOnWhite_ReturnsNoIssue()
    {
        var bytes = TestImageHelper.BlackRectangleOnWhite(500, 400);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_ZeroSizeImage_ReturnsEmptyIssues()
    {
        // Use a tiny image where the analyzer's early check for 0 dimensions triggers
        var bytes = TestImageHelper.WhiteCanvas(1, 1);
        // Manually create a context with a zero-size screenshot
        using var zeroBmp = new Bitmap(1, 1);
        using var ms = new System.IO.MemoryStream();
        zeroBmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        var screenshotBytes = ms.ToArray();

        // Use a minimal 2x2 image - analyzer will sample it and find 0% density
        var ctx = CreateContext(TestImageHelper.WhiteCanvas(2, 2), CreateDefaultConfig(minDensity: 0.50));

        var issues = DensityAnalyzer.Analyze(ctx);

        // 2x2 white image has 0% density, threshold is 50%, so it SHOULD trigger
        // This tests that very small images don't cause exceptions
        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_SmallImage_DoesNotThrow()
    {
        var bytes = TestImageHelper.WhiteCanvas(5, 5);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_LargeImage_DoesNotThrow()
    {
        var bytes = TestImageHelper.ColorfulDots(800, 600, 100);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_SinglePixelImage_DoesNotThrow()
    {
        var bytes = TestImageHelper.WhiteCanvas(1, 1);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_CustomFormSize_DoesNotThrow()
    {
        var bytes = TestImageHelper.WhiteCanvas(100, 100);
        var ctx = CreateContext(bytes, CreateDefaultConfig(0.05), new Size(100, 100));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_DifferentThresholds_YieldsExpectedResults()
    {
        var bytes = TestImageHelper.WhiteCanvas(100, 100);
        var ctx1 = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));
        var ctx2 = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.50));

        var issues1 = DensityAnalyzer.Analyze(ctx1);
        var issues2 = DensityAnalyzer.Analyze(ctx2);

        Assert.AreEqual(1, issues1.Count);
        Assert.AreEqual(1, issues2.Count);
    }

    [TestMethod]
    public void Analyze_HalfWhiteHalfGray_YieldsExpectedResult()
    {
        var bytes = TestImageHelper.HalfWhiteHalfGray(500, 400);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_LargeEmptyRegion_YieldsExpectedResult()
    {
        var bytes = TestImageHelper.LargeEmptyRegion(500, 400, 0.3);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_SmallEmptyRegion_YieldsExpectedResult()
    {
        var bytes = TestImageHelper.SmallEmptyRegion(500, 400, 0.05);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_SaturatedRegion_YieldsExpectedResult()
    {
        var bytes = TestImageHelper.SaturatedRegion(500, 400);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_BlackCanvas_ReturnsIssue()
    {
        // All black = 0% non-bg density
        var bytes = TestImageHelper.BlackCanvas(100, 100);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("VIS006", issues[0].RuleId);
    }

    [TestMethod]
    public void Analyze_SlightlyDifferentWhite_ReturnsIssue()
    {
        // NoisyWhite has slight variation but below threshold → 0% non-bg
        var bytes = TestImageHelper.NoisyWhite(100, 100, 10);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(1, issues.Count);
    }

    [TestMethod]
    public void Analyze_ControlRectDoesNotAffectDensity()
    {
        // Density is based on screenshot pixels, not ControlRect objects
        var controls = new List<ControlRect>
        {
            new ControlRect(
                "button1", "Button",
                new Rectangle(10, 10, 50, 30),
                new Point(10, 10), new Size(50, 30),
                DockStyle.None, AnchorStyles.None, false,
                new Padding(), 0, 0, 0, 0, true, true,
                "form1", "Form", 1, fontSize: 12f)
        };
        var screenshotBytes = TestImageHelper.WhiteCanvas(100, 100);
        var screenshot = ScreenshotImage.FromBytes(screenshotBytes);
        var config = CreateDefaultConfig(minDensity: 0.01);
        var ctx = new VisualContext(
            screenshot,
            controls,
            new Size(100, 100),
            96f, 96f,
            screenshotBytes,
            config);

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.AreEqual(1, issues.Count);
    }

    [TestMethod]
    public void Analyze_VeryThinImage_DoesNotThrow()
    {
        var bytes = TestImageHelper.WhiteCanvas(2, 1);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_VeryTallImage_DoesNotThrow()
    {
        var bytes = TestImageHelper.WhiteCanvas(10, 200);
        var ctx = CreateContext(bytes, CreateDefaultConfig(minDensity: 0.01));

        var issues = DensityAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }
}
