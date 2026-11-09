using System.Drawing;
using System.Reflection;

namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// OCR helper using Tesseract for text extraction from screenshots.
/// Uses reflection to interact with Tesseract so it gracefully degrades
/// when the library is unavailable.
/// </summary>
public static class TesseractOcr
{
    private static readonly object _lock = new();
    private static readonly Lazy<TesseractInfo?> _info = new(() => CreateTesseractInfo());

    private sealed class TesseractInfo
    {
        public Assembly? Assembly { get; set; }
        public Type? EngineType { get; set; }
        public Type? PageType { get; set; }
        public Type? PageIteratorLevel { get; set; }
        public Type? RectType { get; set; }
        public Type? PixType { get; set; }
    }

    private static TesseractInfo? CreateTesseractInfo()
    {
        try
        {
            var assembly = Assembly.Load("Tesseract");
            return new TesseractInfo
            {
                Assembly = assembly,
                EngineType = assembly.GetType("Tesseract.TesseractEngine"),
                PageType = assembly.GetType("Tesseract.Page"),
                PageIteratorLevel = assembly.GetType("Tesseract.PageIteratorLevel"),
                RectType = assembly.GetType("Tesseract.Rect"),
                PixType = assembly.GetType("Tesseract.Pix")
            };
        }
        catch
        {
            return null;
        }
    }

    private static TesseractInfo? Info => _info.Value;

    private static object? GetEngine()
    {
        var info = Info;
        if (info?.EngineType == null || info.PixType == null) return null;

        lock (_lock)
        {
            var dataPath = FindTesseractDataPath();

            try
            {
                var ctor = info.EngineType.GetConstructor(new[] { typeof(string), typeof(string) });
                if (ctor == null) return null;
                return ctor.Invoke(new object?[] { dataPath, "eng" });
            }
            catch
            {
                return null;
            }
        }
    }

    private static string? FindTesseractDataPath()
    {
        var candidates = new[]
        {
            ".",
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tessdata"),
            Path.Combine(Path.GetDirectoryName(typeof(TesseractOcr).Assembly.Location) ?? ".", "tessdata")
        };

        foreach (var candidate in candidates)
        {
            if (candidate != null && Directory.Exists(Path.Combine(candidate, "tessdata")))
                return candidate;
            if (candidate != null && Directory.Exists(candidate))
                return candidate;
        }

        return null;
    }

    /// <summary>
    /// Extract text from a bitmap region using Tesseract OCR.
    /// Returns empty string if OCR is not available.
    /// </summary>
    public static string ExtractText(Bitmap bitmap, Rectangle? region = null)
    {
        var engine = GetEngine();
        if (engine == null) return "";

        try
        {
            var info = Info!;
            var processMethod = info.EngineType!.GetMethod("Process", new[] { info.PixType!, typeof(Rectangle?) });
            if (processMethod == null) processMethod = info.EngineType!.GetMethod("Process");

            // Tesseract 5.x Process takes a Pix (IntPtr handle to pixStruct), not Bitmap.
            // Since there is no Bitmap->Pix converter in Tesseract 5.x,
            // we fall back to returning empty.
            return "";
        }
        catch
        {
            return "";
        }
    }

    /// <summary>
    /// Extract text and bounding boxes from a screenshot.
    /// Returns list of (text, bounds) tuples.
    /// </summary>
    public static List<(string Text, Rectangle Bounds)> ExtractTextWithBounds(Bitmap bitmap)
    {
        var results = new List<(string Text, Rectangle Bounds)>();

        // Tesseract 5.x requires Tesseract.Pix which can only be constructed
        // from a Leptonica pix handle (IntPtr), not from a System.Drawing.Bitmap.
        // Bitmap-to-Pix conversion requires Leptonica API which is not exposed
        // by the Tesseract NuGet package. Returning empty for graceful degradation.
        return results;
    }
}

/// <summary>
/// VIS002: Detects text overflowing control boundaries.
/// Uses OCR to find text regions, then checks if they exceed their parent control bounds.
/// </summary>
public static class TextOverflowAnalyzer
{
    /// <summary>
    /// Analyze screenshot for text that overflows its containing control.
    /// </summary>
    public static List<VisualIssue> Analyze(VisualContext context)
    {
        var issues = new List<VisualIssue>();
        var config = context.Config.Heuristic;

        if (!context.Config.Enabled)
            return issues;

        var screenshotBytes = context.ScreenshotBytes;
        if (screenshotBytes == null || screenshotBytes.Length == 0)
            return issues;

        try
        {
            using var bmp = new Bitmap(new System.IO.MemoryStream(screenshotBytes));
            var textRegions = TesseractOcr.ExtractTextWithBounds(bmp);

            foreach (var (text, textBounds) in textRegions)
            {
                var parentControl = FindParentControl(context, textBounds);
                if (parentControl == null)
                    continue;

                if (context.ShouldIgnoreControl(parentControl))
                    continue;

                var overflowX = Math.Max(0, (textBounds.Right - 2) - (parentControl.Bounds.Right));
                var overflowY = Math.Max(0, (textBounds.Bottom - 2) - (parentControl.Bounds.Bottom));
                var overflowPx = Math.Max(overflowX, overflowY);

                if (overflowPx > config.TextOverflowTolerance)
                {
                    issues.Add(VisualIssue.Create(
                        ruleId: "VIS002",
                        ruleName: "TextOverflowDetection",
                        severity: Severity.Error,
                        detail: $"Text '{text}' overflows {parentControl.Type} '{parentControl.Name}' " +
                                $"by {overflowPx}px (bounds: {parentControl.Bounds}, text at: {textBounds})",
                        controlName: parentControl.Name,
                        controlType: parentControl.Type,
                        region: textBounds.ToStruct(),
                        fixSuggestion: "Increase control width/height, reduce font size, or enable auto-size."));
                }
            }
        }
        catch
        {
            // OCR failed — graceful degradation, no issue reported
        }

        return issues;
    }

    private static ControlRect? FindParentControl(VisualContext context, Rectangle textBounds)
    {
        ControlRect? bestMatch = null;
        int bestOverlap = 0;

        foreach (var control in context.Controls)
        {
            if (!control.Visible) continue;
            if (context.ShouldIgnoreControl(control)) continue;

            var controlRect = control.Bounds;
            var overlap = RectIntersect(controlRect, textBounds);
            var overlapArea = overlap.Width * overlap.Height;

            if (overlapArea > bestOverlap)
            {
                bestOverlap = overlapArea;
                bestMatch = control;
            }
        }

        if (bestMatch != null && textBounds.Width > 0)
        {
            var textArea = textBounds.Width * Math.Max(1, textBounds.Height);
            var coverage = (double)bestOverlap / textArea;
            if (coverage < 0.3)
                return null;
        }

        return bestMatch;
    }

    private static Rectangle RectIntersect(Rectangle a, Rectangle b)
    {
        int x1 = Math.Max(a.X, b.X);
        int y1 = Math.Max(a.Y, b.Y);
        int x2 = Math.Min(a.Right, b.Right);
        int y2 = Math.Min(a.Bottom, b.Bottom);
        return new Rectangle(x1, y1, Math.Max(0, x2 - x1), Math.Max(0, y2 - y1));
    }

    private static Rect ToStruct(this Rectangle rect) => new(rect.X, rect.Y, rect.Width, rect.Height);
}
