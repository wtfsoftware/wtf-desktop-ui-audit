using System.Drawing;
using System.Drawing.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// End-to-end OCR tests. tessdata is auto-downloaded on first use; when the download
/// is unavailable (offline machine) the tests report Inconclusive instead of failing.
/// </summary>
[TestClass]
public class TesseractOcrTests
{
    private static Bitmap RenderText(params string[] words)
    {
        var bmp = new Bitmap(400, 90);
        using var g = Graphics.FromImage(bmp);
        g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
        g.Clear(Color.White);
        using var font = new Font("Arial", 30, FontStyle.Bold, GraphicsUnit.Pixel);
        g.DrawString(string.Join(" ", words), font, Brushes.Black, 10, 20);
        return bmp;
    }

    [TestMethod]
    public void ExtractText_RenderedWords_IsRecognized()
    {
        if (!TesseractOcr.IsAvailable)
            Assert.Inconclusive("tessdata unavailable (offline?)");

        using var bmp = RenderText("Hello", "World");
        var text = TesseractOcr.ExtractText(bmp).ToLowerInvariant();

        StringAssert.Contains(text, "hello");
        StringAssert.Contains(text, "world");
    }

    [TestMethod]
    public void ExtractText_WithRegion_ReadsOnlyRegion()
    {
        if (!TesseractOcr.IsAvailable)
            Assert.Inconclusive("tessdata unavailable (offline?)");

        using var bmp = RenderText("Zebra");
        // OCR the bottom half only — the word is drawn near the top.
        var text = TesseractOcr.ExtractText(bmp, new Rectangle(0, 60, 400, 30));

        Assert.AreEqual("", text);
    }

    [TestMethod]
    public void ExtractTextWithBounds_ReturnsWordBoxes()
    {
        if (!TesseractOcr.IsAvailable)
            Assert.Inconclusive("tessdata unavailable (offline?)");

        using var bmp = RenderText("Hello", "World");
        var words = TesseractOcr.ExtractTextWithBounds(bmp);

        // OCR word segmentation can merge/drop words — assert substance, not exact count.
        Assert.IsTrue(words.Count >= 1, "expected at least one word box");
        Assert.IsTrue(words.All(w => w.Text.Length > 0
            && w.Bounds.Width > 0 && w.Bounds.Height > 0
            && w.Bounds.Right <= bmp.Width && w.Bounds.Bottom <= bmp.Height));
        var allText = string.Concat(words.Select(w => w.Text)).ToLowerInvariant();
        StringAssert.Contains(allText, "hello");
    }
}
