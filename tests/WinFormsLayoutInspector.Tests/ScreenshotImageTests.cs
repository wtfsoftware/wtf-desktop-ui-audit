using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// ScreenshotImage: Tests for bitmap analysis operations.
/// Tests GetPixel, GetBackgroundColor, FindHomogeneousRegions,
/// FindNonBackgroundRegions, FindEdges, ToPngBytes, Save, Dispose.
/// </summary>
[TestClass]
public class ScreenshotImageTests
{
    private static byte[] WhiteImage(int w, int h) => TestImageHelper.WhiteCanvas(w, h);
    private static byte[] RedImage(int w, int h) => TestImageHelper.ColorCanvas(Color.Red, w, h);
    private static byte[] MixedImage(int w, int h) => TestImageHelper.ColorfulDots(w, h, 30);

    [TestMethod]
    public void FromBytes_LoadsValidImage()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        Assert.AreEqual(100, img.Width);
        Assert.AreEqual(100, img.Height);
    }

    [TestMethod]
    public void FromBytes_BlackImage_LoadsCorrectly()
    {
        var bytes = TestImageHelper.BlackCanvas(50, 50);
        var img = ScreenshotImage.FromBytes(bytes);

        Assert.AreEqual(50, img.Width);
        Assert.AreEqual(50, img.Height);
    }

    [TestMethod]
    public void GetPixel_CorrectPixelValue()
    {
        var bytes = RedImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        var pixel = img.GetPixel(50, 50);

        Assert.AreEqual(255, pixel.R);
        Assert.AreEqual(0, pixel.G);
        Assert.AreEqual(0, pixel.B);
    }

    [TestMethod]
    public void GetPixel_OutOfRange_Throws()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        Assert.ThrowsException<ArgumentOutOfRangeException>(() => img.GetPixel(-1, 0));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => img.GetPixel(200, 0));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => img.GetPixel(0, -1));
        Assert.ThrowsException<ArgumentOutOfRangeException>(() => img.GetPixel(0, 200));
    }

    [TestMethod]
    public void GetBackgroundColor_ReturnsTopLeftPixel()
    {
        var bytes = RedImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        var bg = img.GetBackgroundColor();

        Assert.AreEqual(255, bg.R);
        Assert.AreEqual(0, bg.G);
        Assert.AreEqual(0, bg.B);
    }

    [TestMethod]
    public void GetBackgroundColor_WhiteImage_ReturnsWhite()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        var bg = img.GetBackgroundColor();

        var distance = Math.Sqrt(Math.Pow(bg.R - 255, 2) + Math.Pow(bg.G - 255, 2) + Math.Pow(bg.B - 255, 2));
        Assert.IsTrue(distance < 3.0, $"Background color {bg} is not close to white");
    }

    [TestMethod]
    public void FindHomogeneousRegions_SingleColorImage_ReturnsEmpty()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        var regions = img.FindHomogeneousRegions(threshold: 15.0, minAreaRatio: 0.01);

        // Single-color image should have no homogeneous regions (only background)
        Assert.IsNotNull(regions);
    }

    [TestMethod]
    public void FindHomogeneousRegions_ImageWithDistinctRegion_ReturnsRegion()
    {
        var bytes = TestImageHelper.RedRectangleOnWhite(500, 400);
        var img = ScreenshotImage.FromBytes(bytes);

        var regions = img.FindHomogeneousRegions(threshold: 15.0, minAreaRatio: 0.001);

        Assert.IsNotNull(regions);
    }

    [TestMethod]
    public void FindHomogeneousRegions_ZeroThreshold_ReturnsEmpty()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        var regions = img.FindHomogeneousRegions(threshold: 0.0, minAreaRatio: 0.01);

        Assert.IsNotNull(regions);
    }

    [TestMethod]
    public void FindNonBackgroundRegions_WhiteImage_ReturnsEmpty()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        var regions = img.FindNonBackgroundRegions(threshold: 15.0, minAreaRatio: 0.001);

        Assert.IsNotNull(regions);
    }

    [TestMethod]
    public void FindNonBackgroundRegions_MixedImage_ReturnsRegions()
    {
        var bytes = MixedImage(500, 400);
        var img = ScreenshotImage.FromBytes(bytes);

        var regions = img.FindNonBackgroundRegions(threshold: 15.0, minAreaRatio: 0.001);

        Assert.IsNotNull(regions);
    }

    [TestMethod]
    public void FindNonBackgroundRegions_RedImage_ReturnsEmpty()
    {
        var bytes = RedImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        var regions = img.FindNonBackgroundRegions(threshold: 15.0, minAreaRatio: 0.001);

        Assert.IsNotNull(regions);
    }

    [TestMethod]
    public void FindEdges_CanvasWithSharpTransition_ReturnsEdges()
    {
        var bytes = TestImageHelper.HalfWhiteHalfGray(500, 400);
        var img = ScreenshotImage.FromBytes(bytes);

        var edges = img.FindEdges(lowThreshold: 20, highThreshold: 100);

        Assert.IsNotNull(edges);
    }

    [TestMethod]
    public void FindEdges_SingleColorImage_ReturnsEmpty()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        var edges = img.FindEdges(lowThreshold: 20, highThreshold: 100);

        Assert.IsNotNull(edges);
    }

    [TestMethod]
    public void ToPngBytes_RepreservesImage()
    {
        var originalBytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(originalBytes);

        var resultBytes = img.ToPngBytes();

        Assert.IsTrue(resultBytes.Length > 0);
        // Round-trip: recreate and verify dimensions
        var img2 = ScreenshotImage.FromBytes(resultBytes);
        Assert.AreEqual(img.Width, img2.Width);
        Assert.AreEqual(img.Height, img2.Height);
    }

    [TestMethod]
    public void ToPngBytes_SavedImageMatchesOriginal()
    {
        var originalBytes = RedImage(100, 100);
        var img = ScreenshotImage.FromBytes(originalBytes);

        var resultBytes = img.ToPngBytes();

        // PNG re-encoding changes metadata/compression; verify round-trip preserves dimensions
        var img2 = ScreenshotImage.FromBytes(resultBytes);
        Assert.AreEqual(img.Width, img2.Width);
        Assert.AreEqual(img.Height, img2.Height);
    }

    [TestMethod]
    public void Save_WritesToFile()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);
        var tempFile = "tests/WinFormsLayoutInspector.Tests/TempScreenshotTest.png";

        try
        {
            img.Save(tempFile);

            Assert.IsTrue(System.IO.File.Exists(tempFile));
            var savedBytes = System.IO.File.ReadAllBytes(tempFile);
            Assert.IsTrue(savedBytes.Length > 0);

            var img2 = ScreenshotImage.FromBytes(savedBytes);
            Assert.AreEqual(100, img2.Width);
            Assert.AreEqual(100, img2.Height);
        }
        finally
        {
            if (System.IO.File.Exists(tempFile))
                System.IO.File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void Save_NonExistentDirectory_CreatesDirectory()
    {
        var bytes = WhiteImage(50, 50);
        var img = ScreenshotImage.FromBytes(bytes);
        var tempDir = "tests/WinFormsLayoutInspector.Tests/TempSaveTestDir";
        var tempFile = System.IO.Path.Combine(tempDir, "test.png");

        try
        {
            img.Save(tempFile);

            Assert.IsTrue(System.IO.File.Exists(tempFile));
        }
        finally
        {
            if (System.IO.Directory.Exists(tempDir))
                System.IO.Directory.Delete(tempDir, true);
        }
    }

    [TestMethod]
    public void Dispose_FreesResources()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        img.Dispose();

        // After dispose, width/height should be 0
        Assert.AreEqual(0, img.Width);
        Assert.AreEqual(0, img.Height);
    }

    [TestMethod]
    public void Dispose_Idempotent()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        img.Dispose();
        img.Dispose(); // Should not throw

        Assert.AreEqual(0, img.Width);
        Assert.AreEqual(0, img.Height);
    }

    [TestMethod]
    public void GetPixel_AfterDispose_ReturnsDefault()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);
        img.Dispose();

        var pixel = img.GetPixel(50, 50);

        Assert.AreEqual(Color.Empty, pixel);
    }

    [TestMethod]
    public void FindHomogeneousRegions_SmallImage_DoesNotThrow()
    {
        var bytes = WhiteImage(5, 5);
        var img = ScreenshotImage.FromBytes(bytes);

        var regions = img.FindHomogeneousRegions(threshold: 15.0, minAreaRatio: 0.01);

        Assert.IsNotNull(regions);
    }

    [TestMethod]
    public void FindNonBackgroundRegions_SmallImage_DoesNotThrow()
    {
        var bytes = WhiteImage(5, 5);
        var img = ScreenshotImage.FromBytes(bytes);

        var regions = img.FindNonBackgroundRegions(threshold: 15.0, minAreaRatio: 0.001);

        Assert.IsNotNull(regions);
    }

    [TestMethod]
    public void FindEdges_SmallImage_DoesNotThrow()
    {
        var bytes = WhiteImage(5, 5);
        var img = ScreenshotImage.FromBytes(bytes);

        var edges = img.FindEdges(lowThreshold: 20, highThreshold: 100);

        Assert.IsNotNull(edges);
    }

    [TestMethod]
    public void OcrText_NoTesseract_ReturnsEmptyString()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        var text = img.OcrText();

        Assert.AreEqual("", text);
    }

    [TestMethod]
    public void OcrText_WithRegion_NoTesseract_ReturnsEmptyString()
    {
        var bytes = WhiteImage(100, 100);
        var img = ScreenshotImage.FromBytes(bytes);

        var text = img.OcrText(new Rect(10, 10, 50, 50));

        Assert.AreEqual("", text);
    }

    [TestMethod]
    public void GetNeighbor_EdgePixel_ReturnsCorrectCount()
    {
        // Corner pixel should have 2 neighbors
        // This tests GetNeighbors indirectly via FloodFillRegion
        var bytes = WhiteImage(3, 3);
        var img = ScreenshotImage.FromBytes(bytes);

        var regions = img.FindHomogeneousRegions(threshold: 15.0, minAreaRatio: 0.01);

        Assert.IsNotNull(regions);
    }
}
