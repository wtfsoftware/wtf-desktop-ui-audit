using System.Drawing;

namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// VIS006: Detects forms with low visual density.
/// Forms where controls occupy less than the threshold percentage may indicate
/// incomplete layouts or missing controls.
/// </summary>
public static class DensityAnalyzer
{
    /// <summary>
    /// Analyze screenshot for low visual density.
    /// </summary>
    public static List<VisualIssue> Analyze(VisualContext context)
    {
        var issues = new List<VisualIssue>();
        var config = context.Config.Heuristic;

        if (!context.Config.Enabled)
            return issues;

        using var img = context.Screenshot;
        if (img.Width == 0 || img.Height == 0)
            return issues;

        var totalArea = img.Width * img.Height;
        var minDensity = config.MinVisualDensity;

        // Count non-background pixels (sample for performance)
        var nonBgPixels = CountNonBackgroundPixels(img, totalArea);
        var visualDensity = (double)nonBgPixels / totalArea;

        if (visualDensity < minDensity)
        {
            issues.Add(VisualIssue.Create(
                ruleId: "VIS006",
                ruleName: "LowVisualDensity",
                severity: Severity.Info,
                detail: $"Form has low visual density: {visualDensity:P1} of area occupied by controls " +
                        $"(threshold: {minDensity:P1}). May indicate incomplete layout or missing controls.",
                fixSuggestion: "Verify all expected controls are present and visible. " +
                               "Check for accidentally hidden or unloaded controls."));
        }

        return issues;
    }

    private static int CountNonBackgroundPixels(ScreenshotImage img, int totalArea)
    {
        var bg = img.GetBackgroundColor();
        var threshold = 20; // Tolerance for slight anti-aliasing differences

        int sampleCount = 0;
        int nonBgCount = 0;
        int stepX = Math.Max(1, img.Width / 100);
        int stepY = Math.Max(1, img.Height / 100);

        for (int y = 0; y < img.Height; y += stepY)
        {
            for (int x = 0; x < img.Width; x += stepX)
            {
                var c = img.GetPixel(x, y);
                var dist = ColorDistance(c, bg);
                sampleCount++;
                if (dist >= threshold)
                    nonBgCount++;
            }
        }

        // Scale back to full area estimate
        var sampleRatio = (double)sampleCount / totalArea;
        if (sampleRatio < 0.0001) return 0;

        return (int)(nonBgCount / sampleRatio);
    }

    private static double ColorDistance(Color a, Color b)
    {
        var dr = a.R - b.R;
        var dg = a.G - b.G;
        var db = a.B - b.B;
        return Math.Sqrt(dr * dr + dg * dg + db * db);
    }
}
