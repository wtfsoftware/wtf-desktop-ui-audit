using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace WinFormsLayoutInspector;

/// <summary>
/// Headless screenshot capture for visual regression testing.
/// Renders controls to bitmap without requiring a display.
/// </summary>
public static class ScreenshotCapture
{
    /// <summary>
    /// Capture a form as a PNG byte array.
    /// Works in headless mode by rendering to an off-screen bitmap.
    /// </summary>
    public static byte[] CaptureForm(Form form)
    {
        var bmp = new Bitmap(form.Width, form.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.Clear(form.BackColor);

        // Render all controls; Control.Visible is false for controls on a never-shown form,
        // so the effective-visibility check cannot be used headlessly.
        foreach (Control child in form.Controls)
        {
            RenderControl(g, child, child.Bounds);
        }

        return BitmapToPng(bmp);
    }

    /// <summary>
    /// Render a control and its children to a Graphics context.
    /// </summary>
    private static void RenderControl(Graphics g, Control control, Rectangle bounds)
    {
        // Draw control background
        g.FillRectangle(new SolidBrush(control.BackColor), bounds);

        // Draw control text
        if (!string.IsNullOrEmpty(control.Text))
        {
            var textSize = g.MeasureString(control.Text, control.Font);
            g.DrawString(control.Text, control.Font, new SolidBrush(control.ForeColor),
                bounds.X + 2, bounds.Y + 2);
        }

        // Recursively render child controls
        foreach (Control child in control.Controls)
        {
            var childBounds = child.Bounds;
            if (child.Dock == DockStyle.Fill)
            {
                childBounds = Rectangle.Inflate(bounds, -control.Padding.Left, -control.Padding.Top);
            }
            else
            {
                childBounds = new Rectangle(bounds.X + childBounds.X, bounds.Y + childBounds.Y,
                    childBounds.Width, childBounds.Height);
            }
            RenderControl(g, child, childBounds);
        }
    }

    /// <summary>
    /// Convert a bitmap to PNG byte array.
    /// </summary>
    private static byte[] BitmapToPng(Bitmap bitmap)
    {
        using var ms = new MemoryStream();
        bitmap.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    /// <summary>
    /// Save a screenshot to disk for baseline comparison.
    /// </summary>
    public static void Save(byte[] png, string filePath)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath) ?? ".");
        File.WriteAllBytes(filePath, png);
    }

    /// <summary>
    /// Compare two PNG byte arrays and return pixel difference percentage.
    /// </summary>
    public static double Compare(byte[] baseline, byte[] current)
    {
        if (baseline.Length == 0 || current.Length == 0)
            return baseline.Length == current.Length ? 0.0 : 1.0;

        using var bmp1 = new Bitmap(new MemoryStream(baseline));
        using var bmp2 = new Bitmap(new MemoryStream(current));

        if (bmp1.Width != bmp2.Width || bmp1.Height != bmp2.Height)
            return 1.0; // Different sizes = complete mismatch

        int totalPixels = bmp1.Width * bmp1.Height;
        int diffPixels = 0;

        for (int y = 0; y < bmp1.Height; y++)
        {
            for (int x = 0; x < bmp1.Width; x++)
            {
                if (bmp1.GetPixel(x, y) != bmp2.GetPixel(x, y))
                    diffPixels++;
            }
        }

        return (double)diffPixels / totalPixels;
    }

    /// <summary>
    /// Find regions where pixels differ between two images.
    /// Returns list of bounding boxes around diff regions.
    /// </summary>
    public static List<Rectangle> FindDiffRegions(byte[] baseline, byte[] current)
    {
        if (baseline.Length == 0 || current.Length == 0)
            return new List<Rectangle>();

        using var bmp1 = new Bitmap(new MemoryStream(baseline));
        using var bmp2 = new Bitmap(new MemoryStream(current));

        var diffRegions = new List<Rectangle>();
        var visited = new bool[bmp1.Width, bmp1.Height];

        for (int y = 0; y < bmp1.Height; y++)
        {
            for (int x = 0; x < bmp1.Width; x++)
            {
                if (visited[x, y]) continue;
                if (bmp1.GetPixel(x, y) == bmp2.GetPixel(x, y)) continue;

                // Start of a new diff region — flood fill
                var region = FloodFillDiffRegion(bmp1, bmp2, x, y, visited);
                if (!region.IsEmpty)
                    diffRegions.Add(region);
            }
        }

        return diffRegions;
    }

    private static Rectangle FloodFillDiffRegion(Bitmap bmp1, Bitmap bmp2,
        int startX, int startY, bool[,] visited)
    {
        var queue = new Queue<(int x, int y)>();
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

            // Check neighbors
            foreach (var (nx, ny) in GetNeighbors(x, y, bmp1.Width, bmp1.Height))
            {
                if (visited[nx, ny]) continue;
                if (bmp1.GetPixel(nx, ny) == bmp2.GetPixel(nx, ny)) continue;

                visited[nx, ny] = true;
                queue.Enqueue((nx, ny));
            }
        }

        return minX >= maxX && minY >= maxY ? Rectangle.Empty :
            new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private static IEnumerable<(int x, int y)> GetNeighbors(int x, int y, int width, int height)
    {
        if (x > 0) yield return (x - 1, y);
        if (x < width - 1) yield return (x + 1, y);
        if (y > 0) yield return (x, y - 1);
        if (y < height - 1) yield return (x, y + 1);
    }
}
