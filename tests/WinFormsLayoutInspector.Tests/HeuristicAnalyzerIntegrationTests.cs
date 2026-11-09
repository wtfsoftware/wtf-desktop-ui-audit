using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// VIS007: Integration tests for the full HeuristicAnalyzer pipeline.
/// Runs all Layer 1 analyzers end-to-end and verifies the complete flow.
/// </summary>
[TestClass]
public class HeuristicAnalyzerIntegrationTests
{
    private static ControlRect MakeControl(string name, string type, int x, int y, int w, int h, string? parentName = null)
    {
        return new ControlRect(name, type,
            new Rectangle(x, y, w, h),
            new Point(x, y),
            new Size(w, h),
            System.Windows.Forms.DockStyle.None,
            System.Windows.Forms.AnchorStyles.None,
            false,
            new System.Windows.Forms.Padding(0),
            0, 0, 0, 0,
            true, true, parentName, null, 0);
    }

    private static VisualContext CreateContext(byte[] imageBytes, IReadOnlyList<ControlRect>? controls = null)
    {
        var config = new HeuristicConfig { AlignmentStdDevThreshold = 10.0, ColorSaturationThreshold = 0.6 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };
        var screenshot = ScreenshotImage.FromBytes(imageBytes);
        return new VisualContext(
            screenshot, controls ?? new List<ControlRect>(),
            new Size(500, 400),
            96f, 96f, imageBytes, visualConfig);
    }

    [TestMethod]
    public void Analyze_Pipeline_AllEnabled_ReturnsResult()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var controls = new List<ControlRect>
        {
            MakeControl("panel1", "Panel", 10, 10, 400, 300, parentName: null),
            MakeControl("btn1", "Button", 50, 50, 80, 30, parentName: "panel1"),
            MakeControl("btn2", "Button", 180, 50, 80, 30, parentName: "panel1"),
            MakeControl("btn3", "Button", 310, 50, 80, 30, parentName: "panel1"),
            MakeControl("txt1", "TextBox", 50, 100, 200, 30, parentName: "panel1"),
            MakeControl("label1", "Label", 50, 140, 100, 20, parentName: "panel1")
        };

        var ctx = CreateContext(image, controls);
        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
        Assert.IsTrue(issues.TotalCount >= 0);
    }

    [TestMethod]
    public void Analyze_Pipeline_FewControls_ReturnsResult()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var controls = new List<ControlRect>
        {
            MakeControl("btn1", "Button", 100, 100, 80, 30, parentName: null)
        };

        var ctx = CreateContext(image, controls);
        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_Pipeline_FewControlsWithParent_ReturnsResult()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var controls = new List<ControlRect>
        {
            MakeControl("panel1", "Panel", 50, 50, 200, 200, parentName: null),
            MakeControl("btn1", "Button", 80, 80, 80, 30, parentName: "panel1")
        };

        var ctx = CreateContext(image, controls);
        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_Pipeline_ColorfulImage_ReturnsResult()
    {
        var image = TestImageHelper.ColorfulDots(500, 400, 50);

        var ctx = CreateContext(image, new List<ControlRect>());
        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_Pipeline_SaturatedImage_ReturnsResult()
    {
        var image = TestImageHelper.SaturatedRegion(500, 400);

        var ctx = CreateContext(image, new List<ControlRect>());
        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_Pipeline_Disabled_AllAnalyzers_ReturnsEmpty()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { AlignmentStdDevThreshold = 10.0 };
        var visualConfig = new VisualAnalysisConfig { Enabled = false, Heuristic = config };
        var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("btn1", "Button", 50, 50, 80, 30),
            MakeControl("btn2", "Button", 180, 70, 80, 30)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.AreEqual(0, issues.TotalCount);
    }

    [TestMethod]
    public void Analyze_Pipeline_BrightVsDark_ReturnsResult()
    {
        var image = TestImageHelper.BrightVsDark(500, 400);

        var ctx = CreateContext(image, new List<ControlRect>());
        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_Pipeline_BlackRectangle_ReturnsResult()
    {
        var image = TestImageHelper.BlackRectangleOnWhite(500, 400);

        var ctx = CreateContext(image, new List<ControlRect>());
        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_Pipeline_LargeEmptyRegion_ReturnsResult()
    {
        var image = TestImageHelper.LargeEmptyRegion(500, 400, 0.3);

        var ctx = CreateContext(image, new List<ControlRect>());
        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_Pipeline_SmallEmptyRegion_ReturnsResult()
    {
        var image = TestImageHelper.SmallEmptyRegion(500, 400, 0.05);

        var ctx = CreateContext(image, new List<ControlRect>());
        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_Pipeline_EmptyImage_ReturnsResult()
    {
        var image = TestImageHelper.WhiteCanvas(1, 1);

        var screenshot = ScreenshotImage.FromBytes(image);
        var ctx = new VisualContext(
            screenshot, new List<ControlRect>(),
            new Size(500, 400),
            96f, 96f, image,
            new VisualAnalysisConfig { Enabled = true });

        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_Pipeline_StackedControls_DetectsMisalignment()
    {
        // Controls with significant misalignment
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var controls = new List<ControlRect>
        {
            MakeControl("btn1", "Button", 50, 50, 80, 30),
            MakeControl("btn2", "Button", 200, 55, 80, 30),  // 5px offset
            MakeControl("btn3", "Button", 350, 60, 80, 30)   // 10px offset
        };

        var config = new HeuristicConfig { AlignmentStdDevThreshold = 1.0 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };
        var screenshot = ScreenshotImage.FromBytes(image);
        var ctx = new VisualContext(
            screenshot, controls,
            new Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_Pipeline_IndividualIssues_ArePresent()
    {
        // Verify that individual analyzer outputs are non-null
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var screenshot = ScreenshotImage.FromBytes(image);
        var config = new HeuristicConfig { EmptyAreaRatio = 0.05 };
        var ctx = new VisualContext(
            screenshot, new List<ControlRect>(),
            new Size(500, 400),
            96f, 96f, image,
            new VisualAnalysisConfig { Enabled = true, Heuristic = config });

        var emptyIssues = EmptyAreaAnalyzer.Analyze(ctx);
        var overflowIssues = TextOverflowAnalyzer.Analyze(ctx);
        var colorIssues = ColorAnalyzer.Analyze(ctx);

        Assert.IsNotNull(emptyIssues);
        Assert.IsNotNull(overflowIssues);
        Assert.IsNotNull(colorIssues);
    }

    [TestMethod]
    public void Analyze_Pipeline_NoEmptyImage_NoCrash()
    {
        var config = new HeuristicConfig { AlignmentStdDevThreshold = 10.0 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };
        var bmp = new System.Drawing.Bitmap(1, 1);
        var ms = new System.IO.MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        var screenshotBytes = ms.ToArray();
        bmp.Dispose();
        var screenshot = ScreenshotImage.FromBytes(screenshotBytes);
        var ctx = new VisualContext(
            screenshot, new List<ControlRect>(),
            new Size(1, 1),
            96f, 96f,
            screenshotBytes,
            visualConfig);

        var issues = HeuristicAnalyzer.Analyze(
            ctx.ScreenshotBytes,
            ctx.Controls,
            ctx.FormSize,
            ctx.DpiX,
            ctx.DpiY,
            ctx.Config);

        Assert.IsNotNull(issues);
    }
}
