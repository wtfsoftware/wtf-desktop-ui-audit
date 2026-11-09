using SixLabors.ImageSharp.PixelFormats;

namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// VIS004: Detects color anomalies in the screenshot.
/// Finds areas with unexpected saturation/brightness that may indicate
/// wrong colors, debug placeholders, or visual inconsistencies.
/// </summary>
public static class ColorAnalyzer
{
    /// <summary>
    /// Analyze screenshot for color anomalies.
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
        var saturationThreshold = config.ColorSaturationThreshold;

        // Find saturated (highly colorful) regions
        var saturatedRegions = FindSaturatedRegions(img, saturationThreshold, totalArea);

        foreach (var region in saturatedRegions)
        {
            var centerColor = img.GetPixel(region.X + region.Width / 2, region.Y + region.Height / 2);
            var hsl = RgbToHsl(centerColor.R, centerColor.G, centerColor.B);

            // Flag highly saturated, non-neutral colors as potential anomalies
            if (hsl.Saturation > saturationThreshold && hsl.Luminance > 0.2 && hsl.Luminance < 0.9)
            {
                issues.Add(VisualIssue.Create(
                    ruleId: "VIS004",
                    ruleName: "ColorAnomaly",
                    severity: Severity.Info,
                    detail: $"Saturated color region detected: {region.Width}x{region.Height}px at ({region.X},{region.Y}), " +
                            $"HSL({hsl.Hue:F0}°, {hsl.Saturation:P1}, {hsl.Luminance:P1}) — " +
                            "may indicate wrong background color or placeholder",
                    region: region,
                    fixSuggestion: "Verify this color is intentional. Check Color properties of controls in this region."));
            }
        }

        // Check for extreme brightness contrast between adjacent regions
        var brightRegions = FindExtremeBrightnessRegions(img, 240, totalArea);
        foreach (var region in brightRegions)
        {
            // Check if this region is next to a dark region
            var neighbors = FindAdjacentRegions(img, region, 100);
            if (neighbors.Count > 0)
            {
                issues.Add(VisualIssue.Create(
                    ruleId: "VIS004",
                    ruleName: "ColorAnomaly",
                    severity: Severity.Info,
                    detail: $"Extreme brightness region: {region.Width}x{region.Height}px at ({region.X},{region.Y}) " +
                            $"adjacent to darker regions ({neighbors.Count})",
                    region: region,
                    fixSuggestion: "Check for unintended bright backgrounds or missing border controls."));
            }
        }

        return issues;
    }

    private static List<Rect> FindSaturatedRegions(ScreenshotImage img, double saturationThreshold, int totalArea)
    {
        var regions = new List<Rect>();
        var visited = new bool[img.Width, img.Height];
        var minArea = totalArea / 100; // At least 1% of form

        for (int y = 0; y < img.Height; y += 2)
        {
            for (int x = 0; x < img.Width; x += 2)
            {
                if (visited[x, y]) continue;

                var c = img.GetPixel(x, y);
                var hsl = RgbToHsl(c.R, c.G, c.B);

                if (hsl.Saturation >= saturationThreshold)
                {
                    var region = FloodFillSatured(img, x, y, saturationThreshold, visited);
                    if (!region.IsEmpty && region.GetArea() >= minArea)
                    {
                        regions.Add(region);
                    }
                }
            }
        }

        return regions;
    }

    private static List<Rect> FindExtremeBrightnessRegions(ScreenshotImage img, int brightnessThreshold, int totalArea)
    {
        var regions = new List<Rect>();
        var visited = new bool[img.Width, img.Height];
        var minArea = totalArea / 50; // At least 2% of form

        for (int y = 0; y < img.Height; y++)
        {
            for (int x = 0; x < img.Width; x++)
            {
                if (visited[x, y]) continue;

                var c = img.GetPixel(x, y);
                var brightness = (c.R + c.G + c.B) / 3;

                if (brightness >= brightnessThreshold)
                {
                    var region = FloodFillBrightness(img, x, y, brightnessThreshold, visited);
                    if (!region.IsEmpty && region.GetArea() >= minArea)
                    {
                        regions.Add(region);
                    }
                }
            }
        }

        return regions;
    }

    private static List<Rect> FindAdjacentRegions(ScreenshotImage img, Rect region, int darkThreshold)
    {
        var adjacent = new List<Rect>();
        var margin = 10;

        // Check four directions around the region
        var checkRegions = new[]
        {
            new Rect(region.X - margin, region.Y - margin, region.Width + margin * 2, margin), // top
            new Rect(region.X - margin, region.Y + region.Height, region.Width + margin * 2, margin), // bottom
            new Rect(region.X - margin, region.Y, margin, region.Height), // left
            new Rect(region.X + region.Width, region.Y, margin, region.Height) // right
        };

        foreach (var check in checkRegions)
        {
            if (check.X < 0 || check.Y < 0 || check.X + check.Width > img.Width || check.Y + check.Height > img.Height)
                continue;

            var hasDark = false;
            int step = Math.Max(1, check.Width / 10);
            int stepY = Math.Max(1, check.Height / 10);

            for (int y = check.Y; y < check.Y + check.Height && !hasDark; y += stepY)
            {
                for (int x = check.X; x < check.X + check.Width && !hasDark; x += step)
                {
                    var c = img.GetPixel(x, y);
                    var brightness = (c.R + c.G + c.B) / 3;
                    if (brightness < darkThreshold)
                        hasDark = true;
                }
            }

            if (hasDark)
                adjacent.Add(check);
        }

        return adjacent;
    }

    private static Rect FloodFillSatured(ScreenshotImage img, int startX, int startY, double threshold, bool[,] visited)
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

                var c = img.GetPixel(nx, ny);
                var hsl = RgbToHsl(c.R, c.G, c.B);
                if (hsl.Saturation >= threshold)
                    queue.Enqueue((nx, ny));
            }
        }

        return new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private static Rect FloodFillBrightness(ScreenshotImage img, int startX, int startY, int threshold, bool[,] visited)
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

                var c = img.GetPixel(nx, ny);
                var brightness = (c.R + c.G + c.B) / 3;
                if (brightness >= threshold)
                    queue.Enqueue((nx, ny));
            }
        }

        return new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private static (int Hue, double Saturation, double Luminance) RgbToHsl(byte r, byte g, byte b)
    {
        double nr = r / 255.0, ng = g / 255.0, nb = b / 255.0;
        double max = Math.Max(nr, Math.Max(ng, nb));
        double min = Math.Min(nr, Math.Min(ng, nb));
        double l = (max + min) / 2;
        double h = 0, s = 0;

        if (max != min)
        {
            double d = max - min;
            s = l > 0.5 ? d / (2 - max - min) : d / (max + min);

            if (Math.Abs(max - nr) < 0.001)
                h = (ng - nb) / d + (ng < nb ? 6 : 0);
            else if (Math.Abs(max - ng) < 0.001)
                h = (nb - nr) / d + 2;
            else
                h = (nr - ng) / d + 4;

            h /= 6;
        }

        return ((int)(h * 360), s, l);
    }

    private static IEnumerable<(int x, int y)> GetNeighbors(int x, int y, int width, int height)
    {
        if (x > 0) yield return (x - 1, y);
        if (x < width - 1) yield return (x + 1, y);
        if (y > 0) yield return (x, y - 1);
        if (y < height - 1) yield return (x, y + 1);
    }
}
