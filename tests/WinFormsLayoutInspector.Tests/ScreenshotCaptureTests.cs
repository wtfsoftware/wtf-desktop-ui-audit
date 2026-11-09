using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Tests for ScreenshotCapture static class.
/// Covers CaptureForm, Save, Compare, FindDiffRegions.
/// </summary>
[TestClass]
public class ScreenshotCaptureTests
{
    private static byte[] CreatePngBytes(int width, int height, Color color)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(color);
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    private static byte[] CreateTwoTonePng(int width, int height)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        // Left half white, right half black
        g.Clear(Color.White);
        g.FillRectangle(Brushes.Black, width / 2, 0, width / 2, height);
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    [TestMethod]
    public void Save_CreatesDirectoryAndFile()
    {
        var png = CreatePngBytes(50, 50, Color.White);
        var tempDir = Path.Combine(Path.GetTempPath(), $"SCSave_{Guid.NewGuid():N}");
        var filePath = Path.Combine(tempDir, "subdir", "screenshot.png");

        try
        {
            ScreenshotCapture.Save(png, filePath);

            Assert.IsTrue(File.Exists(filePath));
            var saved = File.ReadAllBytes(filePath);
            CollectionAssert.AreEqual(png, saved);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void Save_ExistingDirectory_Overwrites()
    {
        var png1 = CreatePngBytes(10, 10, Color.White);
        var png2 = CreatePngBytes(10, 10, Color.Black);
        var tempFile = Path.Combine(Path.GetTempPath(), $"SCOverwrite_{Guid.NewGuid():N}.png");

        try
        {
            ScreenshotCapture.Save(png1, tempFile);
            ScreenshotCapture.Save(png2, tempFile);

            var saved = File.ReadAllBytes(tempFile);
            CollectionAssert.AreEqual(png2, saved);
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void Compare_IdenticalImages_ReturnsZero()
    {
        var png = CreatePngBytes(50, 50, Color.White);
        var diff = ScreenshotCapture.Compare(png, png);

        Assert.AreEqual(0.0, diff);
    }

    [TestMethod]
    public void Compare_SameSizeDifferentColors_ReturnsHighDiff()
    {
        var white = CreatePngBytes(50, 50, Color.White);
        var black = CreatePngBytes(50, 50, Color.Black);
        var diff = ScreenshotCapture.Compare(white, black);

        Assert.AreEqual(1.0, diff);
    }

    [TestMethod]
    public void Compare_DifferentSizes_ReturnsOne()
    {
        var small = CreatePngBytes(50, 50, Color.White);
        var large = CreatePngBytes(100, 100, Color.White);
        var diff = ScreenshotCapture.Compare(small, large);

        Assert.AreEqual(1.0, diff);
    }

    [TestMethod]
    public void Compare_MinorDifference_ReturnsLowDiff()
    {
        var white = CreatePngBytes(100, 100, Color.White);
        var slightlyDifferent = CreateTwoTonePng(100, 100);
        var diff = ScreenshotCapture.Compare(white, slightlyDifferent);

        // 50% of pixels differ (right half is black)
        Assert.IsTrue(diff > 0.4 && diff < 0.6);
    }

    [TestMethod]
    public void Compare_EmptyByteArrays_ReturnsZero()
    {
        // Two empty arrays should not crash
        var diff = ScreenshotCapture.Compare(Array.Empty<byte>(), Array.Empty<byte>());
        Assert.AreEqual(0.0, diff);
    }

    [TestMethod]
    public void FindDiffRegions_IdenticalImages_ReturnsEmpty()
    {
        var png = CreatePngBytes(50, 50, Color.White);
        var regions = ScreenshotCapture.FindDiffRegions(png, png);

        Assert.AreEqual(0, regions.Count);
    }

    [TestMethod]
    public void FindDiffRegions_DifferentImages_ReturnsRegions()
    {
        var white = CreatePngBytes(50, 50, Color.White);
        var black = CreatePngBytes(50, 50, Color.Black);
        var regions = ScreenshotCapture.FindDiffRegions(white, black);

        Assert.IsTrue(regions.Count > 0);
    }

    [TestMethod]
    public void FindDiffRegions_TwoToneImage_ReturnsOneRegion()
    {
        var white = CreatePngBytes(100, 100, Color.White);
        var twoTone = CreateTwoTonePng(100, 100);
        var regions = ScreenshotCapture.FindDiffRegions(white, twoTone);

        // Should find one region (the black half)
        Assert.IsTrue(regions.Count >= 1);
    }

    [TestMethod]
    public void FindDiffRegions_SmallImage_DoesNotThrow()
    {
        var white = CreatePngBytes(5, 5, Color.White);
        var black = CreatePngBytes(5, 5, Color.Black);
        var regions = ScreenshotCapture.FindDiffRegions(white, black);

        Assert.IsNotNull(regions);
    }

    [TestMethod]
    public void FindDiffRegions_LargeImage_DoesNotThrow()
    {
        var white = CreatePngBytes(200, 200, Color.White);
        var black = CreatePngBytes(200, 200, Color.Black);
        var regions = ScreenshotCapture.FindDiffRegions(white, black);

        Assert.IsNotNull(regions);
        Assert.IsTrue(regions.Count > 0);
    }

    [TestMethod]
    public void FindDiffRegions_RegionHasCorrectBounds()
    {
        // Create images where only a small corner differs
        using var bmp1 = new Bitmap(100, 100);
        using var g1 = Graphics.FromImage(bmp1);
        g1.Clear(Color.White);
        using var ms1 = new MemoryStream();
        bmp1.Save(ms1, ImageFormat.Png);
        var white = ms1.ToArray();

        using var bmp2 = new Bitmap(100, 100);
        using var g2 = Graphics.FromImage(bmp2);
        g2.Clear(Color.White);
        // Make top-left 10x10 black
        g2.FillRectangle(Brushes.Black, 0, 0, 10, 10);
        using var ms2 = new MemoryStream();
        bmp2.Save(ms2, ImageFormat.Png);
        var withCorner = ms2.ToArray();

        var regions = ScreenshotCapture.FindDiffRegions(white, withCorner);

        Assert.IsTrue(regions.Count > 0);
        // The region should be around 10x10
        var region = regions[0];
        Assert.IsTrue(region.Width >= 10 && region.Width <= 12);
        Assert.IsTrue(region.Height >= 10 && region.Height <= 12);
        Assert.AreEqual(0, region.X);
        Assert.AreEqual(0, region.Y);
    }

    [TestMethod]
    public void FindDiffRegions_MultipleDisjointRegions()
    {
        // Create image with two separate black squares on white background
        using var bmp1 = new Bitmap(100, 100);
        using var g1 = Graphics.FromImage(bmp1);
        g1.Clear(Color.White);
        using var ms1 = new MemoryStream();
        bmp1.Save(ms1, ImageFormat.Png);
        var white = ms1.ToArray();

        using var bmp2 = new Bitmap(100, 100);
        using var g2 = Graphics.FromImage(bmp2);
        g2.Clear(Color.White);
        // Top-left 10x10
        g2.FillRectangle(Brushes.Black, 0, 0, 10, 10);
        // Bottom-right 10x10
        g2.FillRectangle(Brushes.Black, 90, 90, 10, 10);
        using var ms2 = new MemoryStream();
        bmp2.Save(ms2, ImageFormat.Png);
        var withTwoSquares = ms2.ToArray();

        var regions = ScreenshotCapture.FindDiffRegions(white, withTwoSquares);

        // Should find 2 separate regions
        Assert.AreEqual(2, regions.Count);
    }

    [TestMethod]
    public void Compare_1x1Images_SameColor_ReturnsZero()
    {
        var png = CreatePngBytes(1, 1, Color.Red);
        var diff = ScreenshotCapture.Compare(png, png);
        Assert.AreEqual(0.0, diff);
    }

    [TestMethod]
    public void Compare_1x1Images_DifferentColor_ReturnsOne()
    {
        var white = CreatePngBytes(1, 1, Color.White);
        var black = CreatePngBytes(1, 1, Color.Black);
        var diff = ScreenshotCapture.Compare(white, black);
        Assert.AreEqual(1.0, diff);
    }
}
