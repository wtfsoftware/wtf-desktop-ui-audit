using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Unit tests for ColorContrast utility (WCAG 2.2 calculations).
/// Pure math — no UI dependencies, high branch coverage potential.
/// </summary>
[TestClass]
public class ColorContrastTests
{
    [TestMethod]
    public void ComputeRelativeLuminance_White_ReturnsMaximum()
    {
        var lum = ColorContrast.ComputeRelativeLuminance(Color.White);
        Assert.AreEqual(1.0f, lum, 0.0001f);
    }

    [TestMethod]
    public void ComputeRelativeLuminance_Black_ReturnsZero()
    {
        var lum = ColorContrast.ComputeRelativeLuminance(Color.Black);
        Assert.AreEqual(0.0f, lum, 0.0001f);
    }

    [TestMethod]
    public void ComputeRelativeLuminance_Red_ReturnsExpectedValue()
    {
        var lum = ColorContrast.ComputeRelativeLuminance(Color.Red);
        // WCAG formula for pure red (255,0,0): 0.2126 * 1.0 = 0.2126
        Assert.AreEqual(0.2126f, lum, 0.001f);
    }

    [TestMethod]
    public void ComputeRelativeLuminance_Green_ReturnsExpectedValue()
    {
        var lum = ColorContrast.ComputeRelativeLuminance(Color.FromArgb(0, 255, 0));
        // WCAG gamma(255)=1.0: 0.2126*0 + 0.7152*1.0 + 0.0722*0 = 0.7152
        Assert.AreEqual(0.7152f, lum, 0.001f);
    }

    [TestMethod]
    public void ComputeRelativeLuminance_Blue_ReturnsExpectedValue()
    {
        var lum = ColorContrast.ComputeRelativeLuminance(Color.Blue);
        // WCAG formula for pure blue (0,0,255): 0.0722 * 1.0 = 0.0722
        Assert.AreEqual(0.0722f, lum, 0.001f);
    }

    [TestMethod]
    public void ComputeRelativeLuminance_Gray50_ReturnsApproximately0p2159()
    {
        var gray = Color.FromArgb(128, 128, 128);
        var lum = ColorContrast.ComputeRelativeLuminance(gray);
        // 128/255 = 0.50196... -> gamma -> 0.2159...
        Assert.IsTrue(lum > 0.21f && lum < 0.22f, $"Expected ~0.2159, got {lum}");
    }

    [TestMethod]
    public void ComputeRelativeLuminance_DarkGray_ReturnsLowValue()
    {
        var dark = Color.FromArgb(30, 30, 30);
        var lum = ColorContrast.ComputeRelativeLuminance(dark);
        Assert.IsTrue(lum < 0.02f, $"Expected < 0.02, got {lum}");
    }

    [TestMethod]
    public void ComputeRelativeLuminance_LightGray_ReturnsHighValue()
    {
        var light = Color.FromArgb(240, 240, 240);
        var lum = ColorContrast.ComputeRelativeLuminance(light);
        Assert.IsTrue(lum > 0.8f, $"Expected > 0.8, got {lum}");
    }

    [TestMethod]
    public void ComputeContrastRatio_WhiteVsBlack_ReturnsMaximum()
    {
        var ratio = ColorContrast.ComputeContrastRatio(Color.White, Color.Black);
        // (1.0 + 0.05) / (0.0 + 0.05) = 21.0
        Assert.AreEqual(21.0f, ratio, 0.01f);
    }

    [TestMethod]
    public void ComputeContrastRatio_SameColors_ReturnsOne()
    {
        var ratio = ColorContrast.ComputeContrastRatio(Color.Red, Color.Red);
        Assert.AreEqual(1.0f, ratio, 0.0001f);
    }

    [TestMethod]
    public void ComputeContrastRatio_Symmetry_Holds()
    {
        var a = Color.FromArgb(100, 150, 200);
        var b = Color.FromArgb(200, 100, 50);
        var forward = ColorContrast.ComputeContrastRatio(a, b);
        var backward = ColorContrast.ComputeContrastRatio(b, a);
        Assert.AreEqual(forward, backward, 0.0001f);
    }

    [TestMethod]
    public void ComputeContrastRatio_WhiteVsWhite_ReturnsOne()
    {
        var ratio = ColorContrast.ComputeContrastRatio(Color.White, Color.White);
        Assert.AreEqual(1.0f, ratio, 0.0001f);
    }

    [TestMethod]
    public void ComputeContrastRatio_BlackVsBlack_ReturnsOne()
    {
        var ratio = ColorContrast.ComputeContrastRatio(Color.Black, Color.Black);
        Assert.AreEqual(1.0f, ratio, 0.0001f);
    }

    [TestMethod]
    public void PassesWcagAA_NormalText_BlackOnWhite_Passes()
    {
        var result = ColorContrast.PassesWcagAA_NormalText(Color.Black, Color.White);
        Assert.IsTrue(result);
    }

    [TestMethod]
    public void PassesWcagAA_NormalText_SameColor_Fails()
    {
        var result = ColorContrast.PassesWcagAA_NormalText(Color.Gray, Color.Gray);
        Assert.IsFalse(result);
    }

    [TestMethod]
    public void PassesWcagAA_NormalText_GrayOnLightGray_Fails()
    {
        var fg = Color.FromArgb(180, 180, 180);
        var bg = Color.FromArgb(220, 220, 220);
        var result = ColorContrast.PassesWcagAA_NormalText(fg, bg);
        // Low contrast should fail
        Assert.IsFalse(result);
    }

    [TestMethod]
    public void PassesWcagAA_NormalText_WhiteOnBlack_Passes()
    {
        var result = ColorContrast.PassesWcagAA_NormalText(Color.White, Color.Black);
        Assert.IsTrue(result);
    }

    [TestMethod]
    public void PassesWcagAA_LargeText_EasierThreshold()
    {
        // Gray that fails AA normal text (4.5:1) but passes AA large text (3.0:1)
        // rgb(148,148,148) on white gives contrast ~3.03:1
        var fg = Color.FromArgb(148, 148, 148);
        var bg = Color.FromArgb(255, 255, 255);
        var normalResult = ColorContrast.PassesWcagAA_NormalText(fg, bg);
        var largeResult = ColorContrast.PassesWcagAA_LargeText(fg, bg);
        Assert.IsFalse(normalResult);
        Assert.IsTrue(largeResult);
    }

    [TestMethod]
    public void PassesWcagAA_LargeText_BlackOnWhite_Passes()
    {
        var result = ColorContrast.PassesWcagAA_LargeText(Color.Black, Color.White);
        Assert.IsTrue(result);
    }

    [TestMethod]
    public void PassesWcagAAA_NormalText_StricterThanAA()
    {
        // Colors that pass AA (4.5:1) but not AAA (7.0:1)
        // rgb(95,95,95) on white gives contrast ~6.39:1
        var fg = Color.FromArgb(95, 95, 95);
        var bg = Color.White;
        var aaResult = ColorContrast.PassesWcagAA_NormalText(fg, bg);
        var aaaResult = ColorContrast.PassesWcagAAA_NormalText(fg, bg);
        Assert.IsTrue(aaResult);
        Assert.IsFalse(aaaResult);
    }

    [TestMethod]
    public void PassesWcagAAA_NormalText_BlackOnWhite_Passes()
    {
        var result = ColorContrast.PassesWcagAAA_NormalText(Color.Black, Color.White);
        Assert.IsTrue(result);
    }

    [TestMethod]
    public void PassesWcagAA_UIComponents_LowerThreshold()
    {
        // UI components need 3.0:1 contrast, easier than text
        // rgb(148,148,148) on white gives contrast ~3.03:1
        var fg = Color.FromArgb(148, 148, 148);
        var bg = Color.White;
        var uiResult = ColorContrast.PassesWcagAA_UIComponents(fg, bg);
        Assert.IsTrue(uiResult);
    }

    [TestMethod]
    public void PassesWcagAA_UIComponents_SameColor_Fails()
    {
        var result = ColorContrast.PassesWcagAA_UIComponents(Color.Blue, Color.Blue);
        Assert.IsFalse(result);
    }

    [TestMethod]
    public void PassesWcagAA_UIComponents_WhiteOnBlack_Passes()
    {
        var result = ColorContrast.PassesWcagAA_UIComponents(Color.White, Color.Black);
        Assert.IsTrue(result);
    }

    [TestMethod]
    public void ComputeContrastRatio_EdgeCase_VeryDarkOnVeryDark()
    {
        var a = Color.FromArgb(10, 10, 10);
        var b = Color.FromArgb(20, 20, 20);
        var ratio = ColorContrast.ComputeContrastRatio(a, b);
        // Very low contrast between similar dark colors
        Assert.IsTrue(ratio > 1.0f && ratio < 2.0f);
    }

    [TestMethod]
    public void ComputeContrastRatio_EdgeCase_VeryLightOnVeryLight()
    {
        var a = Color.FromArgb(250, 250, 250);
        var b = Color.FromArgb(255, 255, 255);
        var ratio = ColorContrast.ComputeContrastRatio(a, b);
        Assert.IsTrue(ratio > 1.0f && ratio < 2.0f);
    }

    [TestMethod]
    public void GammaTable_BlackIndex_ReturnsZero()
    {
        // Color.Black has R=0, G=0, B=0, so index 0 in gamma table
        // 0/255 = 0.0, 0.0 <= 0.04045, so 0.0/12.92 = 0.0
        var lum = ColorContrast.ComputeRelativeLuminance(Color.FromArgb(0, 0, 0));
        Assert.AreEqual(0.0f, lum, 0.0001f);
    }

    [TestMethod]
    public void GammaTable_WhiteIndex_ReturnsOne()
    {
        // Color.White has R=255, G=255, B=255
        var lum = ColorContrast.ComputeRelativeLuminance(Color.FromArgb(255, 255, 255));
        Assert.AreEqual(1.0f, lum, 0.0001f);
    }

    [TestMethod]
    public void ComputeContrastRatio_NearIdenticalColors_ReturnsNearOne()
    {
        var a = Color.FromArgb(100, 100, 100);
        var b = Color.FromArgb(101, 101, 101);
        var ratio = ColorContrast.ComputeContrastRatio(a, b);
        Assert.IsTrue(ratio > 1.0f && ratio < 1.05f);
    }

    [TestMethod]
    public void PassesWcagAA_NormalText_NamedColors_Various()
    {
        // Test several named colors against white background
        Assert.IsTrue(ColorContrast.PassesWcagAA_NormalText(Color.Black, Color.White));
        Assert.IsTrue(ColorContrast.PassesWcagAA_NormalText(Color.White, Color.Black));
        // Color.Red (255,0,0) on white gives 3.9985:1 which fails AA 4.5:1 — use darker red instead
        Assert.IsTrue(ColorContrast.PassesWcagAA_NormalText(Color.FromArgb(139, 0, 0), Color.White));
        Assert.IsTrue(ColorContrast.PassesWcagAA_NormalText(Color.Blue, Color.White));
        // Pure green (0,255,0) on white gives 1.37:1 which fails AA — use darker green
        Assert.IsTrue(ColorContrast.PassesWcagAA_NormalText(Color.FromArgb(0, 100, 0), Color.White));
    }
}
