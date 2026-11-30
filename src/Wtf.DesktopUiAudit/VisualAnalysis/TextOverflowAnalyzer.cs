using System.Drawing;
using Tesseract;

namespace Wtf.DesktopUiAudit.VisualAnalysis;

/// <summary>
/// OCR helper using Tesseract for text extraction from screenshots.
/// English tessdata is auto-downloaded to %LOCALAPPDATA%\LayoutGuard\tessdata
/// on first use; when it cannot be obtained, all methods degrade to empty results.
/// </summary>
public static class TesseractOcr
{
    private const string TrainedDataUrl =
        "https://github.com/tesseract-ocr/tessdata_fast/raw/main/eng.traineddata";

    private static readonly object _lock = new();
    private static TesseractEngine? _engine;
    private static bool _initFailed;

    /// <summary>True when an OCR engine could be initialized (tessdata available).</summary>
    public static bool IsAvailable => GetEngine() != null;

    private static TesseractEngine? GetEngine()
    {
        if (_engine != null || _initFailed)
            return _engine;
        lock (_lock)
        {
            if (_engine != null || _initFailed)
                return _engine;
            try
            {
                var dataPath = ResolveTessDataPath() ?? DownloadTessData();
                if (dataPath == null)
                {
                    _initFailed = true;
                    return null;
                }
                _engine = new TesseractEngine(dataPath, "eng", EngineMode.Default);
                AppDomain.CurrentDomain.ProcessExit += (_, _) => _engine?.Dispose();
            }
            catch
            {
                _initFailed = true;
            }
            return _engine;
        }
    }

    private static string? ResolveTessDataPath()
    {
        var candidates = new[]
        {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tessdata"),
            Path.Combine(Path.GetDirectoryName(typeof(TesseractOcr).Assembly.Location) ?? ".", "tessdata"),
            CachedTessDataDir()
        };
        return candidates.FirstOrDefault(c => File.Exists(Path.Combine(c, "eng.traineddata")));
    }

    private static string CachedTessDataDir() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                     "LayoutGuard", "tessdata");

    private static string? DownloadTessData()
    {
        try
        {
            var dir = CachedTessDataDir();
            Directory.CreateDirectory(dir);
            var target = Path.Combine(dir, "eng.traineddata");
            if (File.Exists(target))
                return dir;

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(120) };
            var bytes = http.GetByteArrayAsync(TrainedDataUrl).GetAwaiter().GetResult();
            var temp = target + ".download";
            File.WriteAllBytes(temp, bytes);
            File.Move(temp, target, overwrite: true);
            return dir;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Extract text from a bitmap (optionally a sub-region) using Tesseract OCR.
    /// Returns empty string if OCR is not available.
    /// </summary>
    public static string ExtractText(Bitmap bitmap, Rectangle? region = null)
    {
        var engine = GetEngine();
        if (engine == null)
            return "";

        try
        {
            // No Rectangle overload on Process in Tesseract 5 core — crop the bitmap instead.
            if (region.HasValue)
            {
                using var cropped = bitmap.Clone(region.Value, bitmap.PixelFormat);
                return ProcessPage(engine, cropped);
            }
            return ProcessPage(engine, bitmap);
        }
        catch
        {
            return "";
        }
    }

    private static string ProcessPage(TesseractEngine engine, Bitmap bitmap)
    {
        using var pix = PixFromBitmap(bitmap);
        using var page = engine.Process(pix);
        return page.GetText().Trim();
    }

    // netstandard build of Tesseract has no System.Drawing interop (Pix.FromImage);
    // round-trip through PNG instead.
    private static Pix PixFromBitmap(Bitmap bitmap)
    {
        using var ms = new MemoryStream();
        bitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        return Pix.LoadFromMemory(ms.ToArray());
    }

    /// <summary>
    /// Extract text lines and their bounding boxes (image coordinates) from a screenshot.
    /// Returns an empty list if OCR is not available.
    /// </summary>
    public static List<(string Text, Rectangle Bounds)> ExtractTextWithBounds(Bitmap bitmap)
    {
        var results = new List<(string Text, Rectangle Bounds)>();
        var engine = GetEngine();
        if (engine == null)
            return results;

        try
        {
            using var pix = PixFromBitmap(bitmap);
            using var page = engine.Process(pix);
            using var iter = page.GetIterator();
            // Fresh iterator is already positioned at the first element — read, then advance.
            do
            {
                var text = (iter.GetText(PageIteratorLevel.TextLine) ?? "").Trim();
                if (text.Length > 0 &&
                    iter.TryGetBoundingBox(PageIteratorLevel.TextLine, out var bounds))
                    results.Add((text, new Rectangle(bounds.X1, bounds.Y1, bounds.X2 - bounds.X1, bounds.Y2 - bounds.Y1)));
            }
            while (iter.Next(PageIteratorLevel.TextLine));
        }
        catch
        {
            // OCR failed — degrade gracefully with whatever was collected
        }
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

                var overflowX = Math.Max(0, (textBounds.Right - 2) - (parentControl.AbsoluteBounds.Right));
                var overflowY = Math.Max(0, (textBounds.Bottom - 2) - (parentControl.AbsoluteBounds.Bottom));
                var overflowPx = Math.Max(overflowX, overflowY);

                if (overflowPx > config.TextOverflowTolerance)
                {
                    issues.Add(VisualIssue.Create(
                        ruleId: "VIS002",
                        ruleName: "TextOverflowDetection",
                        severity: Severity.Error,
                        detail: $"Text '{text}' overflows {parentControl.Type} '{parentControl.Name}' " +
                                $"by {overflowPx}px (bounds: {parentControl.AbsoluteBounds}, text at: {textBounds})",
                        controlName: parentControl.Name,
                        controlType: parentControl.Type,
                        region: textBounds.ToStruct(),
                        fixSuggestion: "Increase control width/height, reduce font size, or enable auto-size."));
                }
            }

            // VIS009 rides the same OCR pass (Tesseract is the expensive step):
            // expected Text vs what pixels actually show, for fixed-size text controls.
            issues.AddRange(TextTruncationDetector.Detect(
                context.Controls.Where(c => !context.ShouldIgnoreControl(c)).ToList(), textRegions, bmp));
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

            var controlRect = control.AbsoluteBounds;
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
