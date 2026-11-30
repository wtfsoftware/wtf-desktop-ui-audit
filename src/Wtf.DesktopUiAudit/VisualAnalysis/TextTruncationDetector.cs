using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Wtf.DesktopUiAudit.VisualAnalysis;

/// <summary>
/// VIS009: proves rendered text is truncated by comparing the control's expected Text
/// with what OCR actually sees inside its bounds. Rectangles cannot catch this case:
/// the geometry estimate says the text fits while the real font (fallback, DPI, hinting)
/// renders it wider, so the control clips it.
/// Conservative by policy - OCR recall on small UI text is partial (measured: 32 chars
/// out of a text-dense form, docs/PROOF-POINTS.md), so missing words alone prove nothing.
/// A finding requires ALL of: the OCR text anchors on the expected first word (or on a
/// >=3-char slice of it), it does not reach the expected last word, and cut evidence:
/// the last OCR line runs to within ~one line height of the control's right edge (cut
/// text fills the control; tail loss from mere OCR misread leaves the line at its
/// natural width), or clipped glyph ink touches the control's bottom edge. GDI discards
/// whole glyphs at a clip - no sliced pixels exist at the edge (measured) - so pixel-
/// slicing is deliberately not required. The bottom-edge evidence can only ever fire
/// for GDI+ compatible text rendering: production GDI (SetCompatibleTextRenderingDefault
/// false, which LayoutChecker's thread forces) skips a wrapped line that does not fit
/// entirely instead of clipping it (measured: zero ink below line 1), so vertically
/// clipped wrapped Labels stay silent. Without evidence - or without a screenshot at
/// all: silence.
/// </summary>
public static class TextTruncationDetector
{
    // types that draw their Text clipped inside their own bounds (AutoSize=false)
    private static readonly HashSet<string> CheckableTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "Label", "Button", "CheckBox", "RadioButton", "LinkLabel",
    };

    public static List<VisualIssue> Detect(
        IReadOnlyList<ControlRect> controls,
        IReadOnlyList<(string Text, Rectangle Bounds)> ocrLines,
        Bitmap? screenshot = null)
    {
        var issues = new List<VisualIssue>();
        if (screenshot == null)
            return issues; // no pixels to verify the cut against - stay silent

        foreach (var ctrl in controls)
        {
            if (!ctrl.Visible || ctrl.AutoSize || string.IsNullOrWhiteSpace(ctrl.Text)
                || !CheckableTypes.Contains(ctrl.Type))
                continue;

            var lines = LinesOnControl(ctrl, ocrLines);
            var bounds = ctrl.AbsoluteBounds;
            var cut = lines.Count > 0 && HasCutEvidence(screenshot, bounds, lines[^1].Bounds);
            var visible = IsTruncated(ctrl.Text, lines, cut);
            if (visible != null)
                issues.Add(VisualIssue.Create(
                    ruleId: "VIS009",
                    ruleName: "TextTruncated",
                    severity: Severity.Error,
                    detail: $"OCR reads \"{visible}\" and the line runs into the control's edge - the full text " +
                            $"'{ctrl.Text}' does not fit as rendered on {ctrl.Type} '{ctrl.Name}'. " +
                            "Increase the control width/font space or shorten the text.",
                    controlName: ctrl.Name,
                    controlType: ctrl.Type,
                    fixSuggestion: "AutoSize the control, widen it, or shorten the text."));
        }
        return issues;
    }

    /// <summary>OCR lines whose box center falls inside the control's bounds.</summary>
    private static List<(string Text, Rectangle Bounds)> LinesOnControl(ControlRect ctrl,
        IReadOnlyList<(string Text, Rectangle Bounds)> ocrLines)
    {
        var bounds = ctrl.AbsoluteBounds;
        return ocrLines
            .Where(l => bounds.Contains(l.Bounds.Left + l.Bounds.Width / 2,
                                       l.Bounds.Top + l.Bounds.Height / 2))
            .OrderBy(l => l.Bounds.Top).ThenBy(l => l.Bounds.Left)
            .ToList();
    }

    /// <summary>
    /// Pure comparator (no OCR/pixel dependency): returns the visible text when truncation
    /// is proven, null when not - including every "OCR just could not read it" case.
    /// </summary>
    public static string? IsTruncated(string expected, List<(string Text, Rectangle Bounds)> lines, bool cutEvidence)
    {
        if (lines.Count == 0 || !cutEvidence)
            return null; // OCR blind here, or no cut evidence - nothing proven

        var exp = Words(expected);
        if (exp.Count == 0)
            return null;

        var visible = string.Join(" ", lines.Select(l => l.Text));
        var got = Words(visible);
        if (got.Count == 0)
            return null;
        if (got[0] != exp[0] &&
            !(got[0].Length >= 3 && exp[0].StartsWith(got[0], StringComparison.Ordinal)))
            return null; // unanchored: OCR reads something else (a >=3-char slice of the first word still anchors)
        if (got[^1] == exp[^1])
            return null; // full text seen - not truncated

        var lastVisible = got[^1];
        var idx = exp.IndexOf(lastVisible);
        if (idx < 0)
        {
            // the last visible token may be a partial of a word sliced mid-glyph
            if (lastVisible.Length < 3 || !exp.Any(w => w.Length > lastVisible.Length && w.StartsWith(lastVisible, StringComparison.Ordinal)))
                return null;
            idx = exp.Count - 2; // proven cut somewhere before the tail
        }
        if (idx >= exp.Count - 1)
            return null;

        return visible.Length > 120 ? visible[..120] + "..." : visible;
    }

    /// <summary>
    /// Pixel proof of a cut: the recognized line fills the control up to its right edge
    /// (gap within ~one line height - GDI drops whole glyphs at the clip, so the line
    /// stops a hair short of the edge, never mid-control), or clipped glyph ink touches
    /// the bottom edge below the recognized line (wrapped line cut vertically).
    /// </summary>
    private static bool HasCutEvidence(Bitmap bmp, Rectangle ctrl, Rectangle lastLine)
    {
        var gap = ctrl.Right - lastLine.Right;
        if (gap >= -2 && gap <= Math.Max(12, lastLine.Height))
            return true;
        return HasInkAtBottomEdge(bmp, ctrl, lastLine);
    }

    private static bool HasInkAtBottomEdge(Bitmap bmp, Rectangle ctrl, Rectangle lastLine)
    {
        var yStart = Math.Max(lastLine.Bottom + 1, ctrl.Bottom - 3); // below recognized text, at the edge
        var yEnd = Math.Min(bmp.Height - 1, ctrl.Bottom - 1);
        if (yEnd < yStart)
            return false;
        var x0 = Math.Max(0, ctrl.Left + 2);
        var x1 = Math.Min(bmp.Width, ctrl.Right - 2);
        if (x1 - x0 < 10)
            return false;

        // background beside the recognized text (never on the edge row we are testing)
        var bg = bmp.GetPixel(x0, Math.Min(bmp.Height - 1, lastLine.Top + lastLine.Height / 2));

        for (var y = yStart; y <= yEnd; y++)
        {
            var inkCount = 0;
            for (var x = x0; x < x1; x++)
                if (IsInk(bmp.GetPixel(x, y), bg))
                    inkCount++;
            if (inkCount > 0 && inkCount < (x1 - x0) * 0.9)
                return true; // sporadic ink = glyph stems clipped at the edge (a border line would be ~solid)
        }
        return false;
    }

    private static bool IsInk(Color p, Color bg) =>
        Math.Abs(p.R - bg.R) > 60 || Math.Abs(p.G - bg.G) > 60 || Math.Abs(p.B - bg.B) > 60;

    private static List<string> Words(string s) => s
        .Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
        .Select(w => new string(w.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant())
        .Where(w => w.Length > 0)
        .ToList();
}
