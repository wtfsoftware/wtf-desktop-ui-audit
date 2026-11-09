using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// VIS002: Tests for TextOverflowAnalyzer.
/// Since OCR is gracefully degraded (returns empty), tests verify
/// that the analyzer handles all code paths without crashing.
/// </summary>
[TestClass]
public class TextOverflowAnalyzerTests
{
    private static ControlRect MakeControl(string name, string type, int x, int y, int w, int h)
    {
        return new ControlRect(name, type,
            new System.Drawing.Rectangle(x, y, w, h),
            new System.Drawing.Point(x, y),
            new System.Drawing.Size(w, h),
            System.Windows.Forms.DockStyle.None,
            System.Windows.Forms.AnchorStyles.None,
            false,
            new System.Windows.Forms.Padding(0),
            0, 0, 0, 0,
            true, true, null, null, 0);
    }

    [TestMethod]
    public void Analyze_NoOcr_ReturnsEmptyIssues()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("textBox1", "TextBox", 10, 10, 200, 30),
            MakeControl("label1", "Label", 10, 50, 100, 20)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_Disabled_ReturnsEmpty()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var visualConfig = new VisualAnalysisConfig { Enabled = false, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var ctx = new VisualContext(
            screenshot, new List<ControlRect>(),
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_EmptyScreenshotBytes_ReturnsEmpty()
    {
        var visualConfig = new VisualAnalysisConfig { Enabled = true };

        using var screenshot = ScreenshotImage.FromBytes(TestImageHelper.WhiteCanvas(500, 400));
        var ctx = new VisualContext(
            screenshot, new List<ControlRect>(),
            new System.Drawing.Size(500, 400),
            96f, 96f, null!, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_ZeroLengthScreenshotBytes_ReturnsEmpty()
    {
        var visualConfig = new VisualAnalysisConfig { Enabled = true };

        using var screenshot = ScreenshotImage.FromBytes(TestImageHelper.WhiteCanvas(500, 400));
        var ctx = new VisualContext(
            screenshot, new List<ControlRect>(),
            new System.Drawing.Size(500, 400),
            96f, 96f, Array.Empty<byte>(), visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_ControlInExcludedTypes_ReturnsEmpty()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var ignores = new VisualAnalysis.IgnoreConfig { ControlTypes = new List<string> { "TextBox" } };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config, Ignores = ignores };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("textBox1", "TextBox", 10, 10, 200, 30),
            MakeControl("label1", "Label", 10, 50, 100, 20)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_VisibleFalseControl_ReturnsEmpty()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var invisibleControl = new ControlRect("hiddenBox", "TextBox",
            new System.Drawing.Rectangle(10, 10, 200, 30),
            new System.Drawing.Point(10, 10),
            new System.Drawing.Size(200, 30),
            System.Windows.Forms.DockStyle.None,
            System.Windows.Forms.AnchorStyles.None,
            false,
            new System.Windows.Forms.Padding(0),
            0, 0, 0, 0,
            false, true, null, null, 0);
        var ctx = new VisualContext(
            screenshot, new List<ControlRect> { invisibleControl },
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_ZeroTolerance_ReturnsEmpty()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 0 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("textBox1", "TextBox", 10, 10, 200, 30)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_HighTolerance_ReturnsEmpty()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 10000 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("textBox1", "TextBox", 10, 10, 200, 30)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_EmptyControlsList_ReturnsEmpty()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var ctx = new VisualContext(
            screenshot, new List<ControlRect>(),
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_MultipleControls_ReturnsEmpty()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("textBox1", "TextBox", 10, 10, 200, 30),
            MakeControl("label1", "Label", 10, 50, 100, 20),
            MakeControl("button1", "Button", 10, 80, 80, 25),
            MakeControl("comboBox1", "ComboBox", 10, 115, 150, 25),
            MakeControl("checkBox1", "CheckBox", 10, 150, 100, 20)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_ControlsWithExtremeCoordinates_ReturnsEmpty()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("tiny1", "TextBox", 0, 0, 1, 1),
            MakeControl("corner1", "TextBox", 490, 390, 10, 10)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_ControlNameOnlyInIgnores_ReturnsEmpty()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var ignores = new VisualAnalysis.IgnoreConfig { ControlNames = new List<string> { "textBox1" } };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config, Ignores = ignores };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("textBox1", "TextBox", 10, 10, 200, 30)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_ColorfulImage_ReturnsEmpty()
    {
        var image = TestImageHelper.ColorfulDots(500, 400, 50);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("textBox1", "TextBox", 10, 10, 200, 30)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_BlackCanvas_ReturnsEmpty()
    {
        var image = TestImageHelper.BlackCanvas(500, 400);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("textBox1", "TextBox", 10, 10, 200, 30)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_NoisyImage_ReturnsEmpty()
    {
        var image = TestImageHelper.NoisyWhite(500, 400, 50);
        var config = new HeuristicConfig { TextOverflowTolerance = 5 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };

        using var screenshot = ScreenshotImage.FromBytes(image);
        var controls = new List<ControlRect>
        {
            MakeControl("textBox1", "TextBox", 10, 10, 200, 30)
        };
        var ctx = new VisualContext(
            screenshot, controls,
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = TextOverflowAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }
}
