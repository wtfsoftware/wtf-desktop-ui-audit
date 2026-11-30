using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Wtf.DesktopUiAudit;
using Wtf.DesktopUiAudit.VisualAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Tests for TextTruncationDetector (VIS009): a finding requires OCR anchored on the
/// expected first word, the expected tail missing, and pixel ink after the last
/// recognized word (the sliced glyph). Every "OCR just could not read it" case must
/// stay silent.
/// </summary>
[TestClass]
public class TextTruncationDetectorTests
{
    private static ControlRect MakeControl(string name, string type, int x, int y, int w, int h,
        string? text = null, bool autoSize = false, bool visible = true)
    {
        return new ControlRect(name, type,
            new Rectangle(x, y, w, h), new Point(x, y), new Size(w, h),
            DockStyle.None, AnchorStyles.None, autoSize, new Padding(0),
            0, 0, 0, 0, visible, true, null, null, 0, text: text);
    }

    private const string FullText = "Very long localized label that cannot fit";
    private static readonly Rectangle CtrlBounds = new(10, 40, 120, 30);

    // OCR line box; right=125 hugs the control's right edge (cut text fills the control),
    // right=75 ends mid-control (tail loss would be OCR recall, not a cut)
    private static (string, Rectangle) Line(string text, int right = 75) =>
        (text, new Rectangle(CtrlBounds.Left + 2, CtrlBounds.Top + 6, right - CtrlBounds.Left - 2, 15));

    #region IsTruncated (pure comparator)

    [TestMethod]
    public void IsTruncated_FullTextRead_ReturnsNull()
    {
        var lines = new List<(string, Rectangle)> { Line("Very long localized label that cannot fit", 125) };
        Assert.IsNull(TextTruncationDetector.IsTruncated(FullText, lines, cutEvidence: true));
    }

    [TestMethod]
    public void IsTruncated_TailMissing_WithInk_ReturnsVisibleText()
    {
        var lines = new List<(string, Rectangle)> { Line("Very long localized") };
        Assert.AreEqual("Very long localized", TextTruncationDetector.IsTruncated(FullText, lines, cutEvidence: true));
    }

    [TestMethod]
    public void IsTruncated_TailMissing_NoInk_ReturnsNull()
    {
        // tail loss is OCR recall, not a cut: nothing rendered after the last word
        var lines = new List<(string, Rectangle)> { Line("Very long localized") };
        Assert.IsNull(TextTruncationDetector.IsTruncated(FullText, lines, cutEvidence: false));
    }

    [TestMethod]
    public void IsTruncated_OcrBlind_ReturnsNull()
    {
        Assert.IsNull(TextTruncationDetector.IsTruncated(FullText, new List<(string, Rectangle)>(), cutEvidence: true));
    }

    [TestMethod]
    public void IsTruncated_UnanchoredFirstWord_ReturnsNull()
    {
        var lines = new List<(string, Rectangle)> { Line("Groups Settings") };
        Assert.IsNull(TextTruncationDetector.IsTruncated(FullText, lines, cutEvidence: true));
    }

    [TestMethod]
    public void IsTruncated_MidWordPartialSlice_ReturnsVisibleText()
    {
        // last token "lab" is a >=3-char prefix of the longer expected word "label"
        var lines = new List<(string, Rectangle)> { Line("Very long localized lab") };
        Assert.AreEqual("Very long localized lab", TextTruncationDetector.IsTruncated(FullText, lines, cutEvidence: true));
    }

    [TestMethod]
    public void IsTruncated_TwoCharPartial_ReturnsNull()
    {
        var lines = new List<(string, Rectangle)> { Line("Very long localized la") };
        Assert.IsNull(TextTruncationDetector.IsTruncated(FullText, lines, cutEvidence: true));
    }

    [TestMethod]
    public void IsTruncated_PunctuationInsensitiveMatch_ReturnsNull()
    {
        var lines = new List<(string, Rectangle)> { Line("Very long, localized label - that cannot fit!", 125) };
        Assert.IsNull(TextTruncationDetector.IsTruncated("Very long localized label that cannot fit", lines, cutEvidence: true));
    }

    [TestMethod]
    public void IsTruncated_SingleWordCutAfterFirstWord_ReturnsVisibleText()
    {
        var lines = new List<(string, Rectangle)> { Line("Apply") };
        Assert.AreEqual("Apply", TextTruncationDetector.IsTruncated("Apply Changes Now", lines, cutEvidence: true));
    }

    [TestMethod]
    public void IsTruncated_SlicedSingleWord_AnchorsOnPrefix()
    {
        // one unbreakable word sliced mid-glyph: first token is a prefix of the expected word
        var lines = new List<(string, Rectangle)> { Line("Supercalifragilisticexpiali") };
        Assert.AreEqual("Supercalifragilisticexpiali",
            TextTruncationDetector.IsTruncated("Supercalifragilisticexpialidocious-tail", lines, cutEvidence: true));
    }

    #endregion

    #region Detect

    private static Bitmap MakeBlankScreenshot()
    {
        // white 150x90 "screenshot"; the control occupies (10,40,120,30)
        var bmp = new Bitmap(150, 90);
        using (var g = Graphics.FromImage(bmp))
            g.Clear(Color.White);
        return bmp;
    }

    [TestMethod]
    public void Detect_LineRunsToEdge_ReportsVis009Error()
    {
        var ctrl = MakeControl("lblInfo", "Label", 10, 40, 120, 30, text: FullText);
        var ocr = new List<(string, Rectangle)> { Line("Very long localized", right: 120) };

        using var bmp = MakeBlankScreenshot();
        var issues = TextTruncationDetector.Detect(new[] { ctrl }, ocr, bmp);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("VIS009", issues[0].RuleId);
        Assert.AreEqual(Severity.Error, issues[0].Severity);
        Assert.AreEqual("lblInfo", issues[0].ControlName);
    }

    [TestMethod]
    public void Detect_LineEndsMidControl_ReportsNothing()
    {
        // tail loss is OCR recall, not a cut: the line stops at its natural width
        var ctrl = MakeControl("lblInfo", "Label", 10, 40, 120, 30, text: FullText);
        var ocr = new List<(string, Rectangle)> { Line("Very long localized") };

        using var bmp = MakeBlankScreenshot();
        Assert.AreEqual(0, TextTruncationDetector.Detect(new[] { ctrl }, ocr, bmp).Count);
    }

    [TestMethod]
    public void Detect_NoScreenshot_ReportsNothing()
    {
        var ctrl = MakeControl("lblInfo", "Label", 10, 40, 120, 30, text: FullText);
        var ocr = new List<(string, Rectangle)> { Line("Very long localized") };
        Assert.AreEqual(0, TextTruncationDetector.Detect(new[] { ctrl }, ocr).Count);
        Assert.AreEqual(0, TextTruncationDetector.Detect(new[] { ctrl }, ocr, null).Count);
    }

    [TestMethod]
    public void Detect_AutoSizeLabel_Skipped()
    {
        var ctrl = MakeControl("lbl", "Label", 10, 40, 120, 30, text: FullText, autoSize: true);
        var ocr = new List<(string, Rectangle)> { Line("Very long localized", right: 120) };
        using var bmp = MakeBlankScreenshot();
        Assert.AreEqual(0, TextTruncationDetector.Detect(new[] { ctrl }, ocr, bmp).Count);
    }

    [TestMethod]
    public void Detect_TextBox_Skipped()
    {
        var ctrl = MakeControl("txt", "TextBox", 10, 40, 120, 30, text: FullText);
        var ocr = new List<(string, Rectangle)> { Line("Very long localized", right: 120) };
        using var bmp = MakeBlankScreenshot();
        Assert.AreEqual(0, TextTruncationDetector.Detect(new[] { ctrl }, ocr, bmp).Count);
    }

    [TestMethod]
    public void Detect_InvisibleOrEmptyText_Skipped()
    {
        var hidden = MakeControl("lbl", "Label", 10, 40, 120, 30, text: FullText, visible: false);
        var empty = MakeControl("lbl2", "Label", 10, 40, 120, 30, text: "   ");
        var ocr = new List<(string, Rectangle)> { Line("Very long localized", right: 120) };
        using var bmp = MakeBlankScreenshot();
        Assert.AreEqual(0, TextTruncationDetector.Detect(new[] { hidden, empty }, ocr, bmp).Count);
    }

    [TestMethod]
    public void Detect_OcrLinesOnOtherControl_NotAttributed()
    {
        // OCR line center falls outside the label bounds -> no lines anchor to it
        var ctrl = MakeControl("lbl", "Label", 10, 40, 120, 30, text: FullText);
        var ocr = new List<(string, Rectangle)> { ("Very long localized", new Rectangle(300, 300, 66, 15)) };
        using var bmp = MakeBlankScreenshot();
        Assert.AreEqual(0, TextTruncationDetector.Detect(new[] { ctrl }, ocr, bmp).Count);
    }

    [TestMethod]
    public void Detect_Button_TypeIsChecked()
    {
        var ctrl = MakeControl("btn", "Button", 10, 40, 120, 30, text: "Save Changes Immediately");
        var ocr = new List<(string, Rectangle)> { Line("Save Changes", right: 120) };
        using var bmp = MakeBlankScreenshot();
        Assert.AreEqual(1, TextTruncationDetector.Detect(new[] { ctrl }, ocr, bmp).Count);
    }

    [TestMethod]
    public void Detect_VerticallyClippedLine_ReportsVis009()
    {
        // Only reachable for GDI+ compatible rendering: production GDI skips a wrapped
        // line that does not fit entirely (measured zero ink), but an externally supplied
        // screenshot can show glyph stems clipped at the bottom edge.
        var ctrl = MakeControl("lblInfo", "Label", 10, 40, 120, 30, text: FullText);
        var ocr = new List<(string, Rectangle)> { Line("Very long") };

        using var bmp = new Bitmap(150, 90);
        using (var g = Graphics.FromImage(bmp))
            g.Clear(Color.White);
        for (var x = 20; x < 100; x += 9)
            bmp.SetPixel(x, 68, Color.Black); // sporadic stems at ctrl.Bottom-2

        var issues = TextTruncationDetector.Detect(new[] { ctrl }, ocr, bmp);
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("VIS009", issues[0].RuleId);
    }

    [TestMethod]
    public void Detect_SolidBottomBorderOnly_NotCutEvidence()
    {
        // a FixedSingle border line (solid row) must not be mistaken for clipped glyphs
        var ctrl = MakeControl("lblInfo", "Label", 10, 40, 120, 30, text: FullText);
        var ocr = new List<(string, Rectangle)> { Line("Very long") };

        using var bmp = new Bitmap(150, 90);
        using (var g = Graphics.FromImage(bmp))
            g.Clear(Color.White);
        for (var x = 10; x < 130; x++)
            bmp.SetPixel(x, 69, Color.Gray); // solid border row at ctrl.Bottom-1

        Assert.AreEqual(0, TextTruncationDetector.Detect(new[] { ctrl }, ocr, bmp).Count);
    }

    #endregion
}
