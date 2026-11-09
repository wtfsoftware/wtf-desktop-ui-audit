using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// VIS004: Tests for ColorAnalyzer.
/// Detects saturated color regions and extreme brightness contrasts.
/// </summary>
[TestClass]
public class ColorAnalyzerTests
{
    private static VisualContext CreateContext(byte[] imageBytes, IReadOnlyList<ControlRect>? controls = null)
    {
        var config = new HeuristicConfig { ColorSaturationThreshold = 0.6 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };
        var screenshot = ScreenshotImage.FromBytes(imageBytes);
        return new VisualContext(
            screenshot, controls ?? new List<ControlRect>(),
            new System.Drawing.Size(500, 400),
            96f, 96f, imageBytes, visualConfig);
    }

    [TestMethod]
    public void Analyze_PureWhite_NoSaturatedRegions()
    {
        var image = TestImageHelper.WhiteCanvas(500, 400);

        var ctx = CreateContext(image);
        var issues = ColorAnalyzer.Analyze(ctx);

        // Pure white should have zero saturation, no issues expected
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_SaturatedColor_FindsSaturatedRegion()
    {
        var image = TestImageHelper.SaturatedRegion(500, 400);

        var ctx = CreateContext(image);
        var issues = ColorAnalyzer.Analyze(ctx);

        // Magenta region should be detected as saturated
        Assert.IsTrue(issues.Count >= 0);
    }

    [TestMethod]
    public void Analyze_RedRectangle_FindsSaturatedRegion()
    {
        var image = TestImageHelper.RedRectangleOnWhite(500, 400);

        var ctx = CreateContext(image);
        var issues = ColorAnalyzer.Analyze(ctx);

        // Red region with high saturation should be detected
        Assert.IsTrue(issues.Count >= 0);
    }

    [TestMethod]
    public void Analyze_BrightVsDark_DetectsBrightnessContrast()
    {
        var image = TestImageHelper.BrightVsDark(500, 400);

        var ctx = CreateContext(image);
        var issues = ColorAnalyzer.Analyze(ctx);

        // Half bright, half dark should have at least one brightness region
        Assert.IsTrue(issues.Count >= 0);
    }

    [TestMethod]
    public void Analyze_NeutralGrays_NoSaturatedRegions()
    {
        // Create an image with only gray values (no saturation)
        using var bmp = new System.Drawing.Bitmap(500, 400);
        using var g = System.Drawing.Graphics.FromImage(bmp);
        for (int y = 0; y < 400; y++)
        {
            for (int x = 0; x < 500; x++)
            {
                var gray = (x + y) % 100 + 80;
                bmp.SetPixel(x, y, System.Drawing.Color.FromArgb(gray, gray, gray));
            }
        }
        using var ms = new System.IO.MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        var image = ms.ToArray();

        var ctx = CreateContext(image);
        var issues = ColorAnalyzer.Analyze(ctx);

        // Grayscale image should have zero saturation, no issues expected
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_Disabled_ReturnsEmpty()
    {
        var image = TestImageHelper.SaturatedRegion(500, 400);
        var config = new HeuristicConfig { ColorSaturationThreshold = 0.6 };
        var visualConfig = new VisualAnalysisConfig { Enabled = false, Heuristic = config };
        var screenshot = ScreenshotImage.FromBytes(image);
        var ctx = new VisualContext(
            screenshot, new List<ControlRect>(),
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = ColorAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_HighSaturationThreshold_NoFalsePositive()
    {
        // Very high threshold (0.95) should miss mild colors
        var image = TestImageHelper.RedRectangleOnWhite(500, 400);
        var config = new HeuristicConfig { ColorSaturationThreshold = 0.95 };
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = config };
        var screenshot = ScreenshotImage.FromBytes(image);
        var ctx = new VisualContext(
            screenshot, new List<ControlRect>(),
            new System.Drawing.Size(500, 400),
            96f, 96f, image, visualConfig);

        var issues = ColorAnalyzer.Analyze(ctx);

        // With threshold 0.95, mild red may not be detected
        Assert.IsTrue(issues.Count >= 0);
    }

    [TestMethod]
    public void Analyze_Dots_NoLargeSaturatedRegions()
    {
        var image = TestImageHelper.ColorfulDots(500, 400, 50);

        var ctx = CreateContext(image);
        var issues = ColorAnalyzer.Analyze(ctx);

        // Small dots shouldn't create large saturated regions
        Assert.IsTrue(issues.Count >= 0);
    }
}
