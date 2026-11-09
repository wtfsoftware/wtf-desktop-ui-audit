using System.Drawing;

namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// VIS001: Detects large empty/homogeneous areas on the form.
/// Empty areas may indicate unrendered controls or broken layout.
/// </summary>
public static class EmptyAreaAnalyzer
{
    /// <summary>
    /// Analyze screenshot for large homogeneous (empty-looking) regions.
    /// These regions may indicate unrendered controls, whitespace, or layout issues.
    /// </summary>
    public static List<VisualIssue> Analyze(VisualContext context)
    {
        var issues = new List<VisualIssue>();
        var config = context.Config.Heuristic;

        if (!context.Config.Enabled || config.EmptyAreaRatio <= 0)
            return issues;

        using var img = context.Screenshot;
        if (img.Width == 0 || img.Height == 0)
            return issues;

        var totalArea = img.Width * img.Height;
        var minArea = (int)(totalArea * config.EmptyAreaRatio);

        // Find homogeneous regions (excluding the background color)
        var bg = img.GetBackgroundColor();
        var regions = FindLargeRegions(img, bg, config.RegionGrowingThreshold, minArea);

        foreach (var region in regions)
        {
            // Classify the region color
            var centerColor = img.GetPixel(region.X + region.Width / 2, region.Y + region.Height / 2);
            var isLikelyEmpty = IsLikelyEmptyColor(centerColor);

            if (isLikelyEmpty)
            {
                issues.Add(VisualIssue.Create(
                    ruleId: "VIS001",
                    ruleName: "EmptyAreaWarning",
                    severity: Severity.Warning,
                    detail: $"Large empty area detected: {region.Width}x{region.Height}px at ({region.X},{region.Y}), " +
                            $" occupying {region.GetArea() / (double)totalArea:P1} of form",
                    region: region,
                    fixSuggestion: "Check for controls that may not be rendering in this area. " +
                                   "Verify Parent property and Visible flag."));
            }
        }

        return issues;
    }

    private static List<Rect> FindLargeRegions(ScreenshotImage img, Color bgColor, double threshold, int minArea)
    {
        var regions = new List<Rect>();
        var visited = new bool[img.Width, img.Height];

        for (int y = 0; y < img.Height; y++)
        {
            for (int x = 0; x < img.Width; x++)
            {
                if (visited[x, y]) continue;

                var color = img.GetPixel(x, y);
                var dist = ColorDistance(color, bgColor);

                if (dist < threshold)
                {
                    SkipRegion(img, x, y, bgColor, threshold, visited);
                    continue;
                }

                // Non-background region — check if homogeneous enough to be "empty"
                var region = FloodFillRegion(img, x, y, color, threshold, visited);
                if (!region.IsEmpty && region.GetArea() >= minArea)
                {
                    // Check if this region is mostly uniform (not text, not image)
                    var colorVariance = ComputeColorVariance(img, region);
                    if (colorVariance < 50) // Low variance = uniform fill = "empty"
                    {
                        regions.Add(region);
                    }
                }
            }
        }

        return regions;
    }

    private static void SkipRegion(ScreenshotImage img, int startX, int startY, Color seedColor, double threshold, bool[,] visited)
    {
        var queue = new System.Collections.Generic.Queue<(int x, int y)>();
        queue.Enqueue((startX, startY));
        visited[startX, startY] = true;

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (nx, ny) in GetNeighbors(x, y, img.Width, img.Height))
            {
                if (visited[nx, ny]) continue;
                visited[nx, ny] = true;

                var color = img.GetPixel(nx, ny);
                if (ColorDistance(color, seedColor) < threshold)
                    queue.Enqueue((nx, ny));
            }
        }
    }

    private static Rect FloodFillRegion(ScreenshotImage img, int startX, int startY, Color seedColor, double threshold, bool[,] visited)
    {
        var queue = new System.Collections.Generic.Queue<(int x, int y)>();
        queue.Enqueue((startX, startY));
        visited[startX, startY] = true;

        int minX = startX, maxX = startX;
        int minY = startY, maxY = startY;

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            minX = Math.Min(minX, x);
            maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y);
            maxY = Math.Max(maxY, y);

            foreach (var (nx, ny) in GetNeighbors(x, y, img.Width, img.Height))
            {
                if (visited[nx, ny]) continue;
                visited[nx, ny] = true;

                var color = img.GetPixel(nx, ny);
                if (ColorDistance(color, seedColor) < threshold)
                    queue.Enqueue((nx, ny));
            }
        }

        return new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private static double ComputeColorVariance(ScreenshotImage img, Rect region)
    {
        if (region.IsEmpty) return 0;

        var pixelCount = region.Width * region.Height;
        if (pixelCount == 0) return 0;

        double sumR = 0, sumG = 0, sumB = 0;
        double sumR2 = 0, sumG2 = 0, sumB2 = 0;

        int stepX = Math.Max(1, region.Width / 20);
        int stepY = Math.Max(1, region.Height / 20);

        for (int y = region.Y; y < region.Y + region.Height; y += stepY)
        {
            for (int x = region.X; x < region.X + region.Width; x += stepX)
            {
                var c = img.GetPixel(x, y);
                sumR += c.R; sumG += c.G; sumB += c.B;
                sumR2 += c.R * c.R; sumG2 += c.G * c.G; sumB2 += c.B * c.B;
            }
        }

        int samples = (region.Width / stepX) * (region.Height / stepY);
        if (samples == 0) return 0;

        double meanR = sumR / samples, meanG = sumG / samples, meanB = sumB / samples;
        double varR = sumR2 / samples - meanR * meanR;
        double varG = sumG2 / samples - meanG * meanG;
        double varB = sumB2 / samples - meanB * meanB;

        return (varR + varG + varB) / 3;
    }

    private static bool IsLikelyEmptyColor(Color c)
    {
        // White, light gray, or very similar tones
        var avg = (c.R + c.G + c.B) / 3;
        var spread = Math.Max((byte)Math.Abs(c.R - c.G), Math.Abs(c.G - c.B));
        return avg > 200 && spread < 20; // Light + uniform
    }

    private static double ColorDistance(Color a, Color b)
    {
        var dr = a.R - b.R;
        var dg = a.G - b.G;
        var db = a.B - b.B;
        return Math.Sqrt(dr * dr + dg * dg + db * db);
    }

    private static IEnumerable<(int x, int y)> GetNeighbors(int x, int y, int width, int height)
    {
        if (x > 0) yield return (x - 1, y);
        if (x < width - 1) yield return (x + 1, y);
        if (y > 0) yield return (x, y - 1);
        if (y < height - 1) yield return (x, y + 1);
    }
}
