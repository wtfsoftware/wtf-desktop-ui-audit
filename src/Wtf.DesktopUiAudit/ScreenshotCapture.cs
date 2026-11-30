using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace Wtf.DesktopUiAudit;

/// <summary>
/// Headless screenshot capture for visual regression testing.
/// Renders controls to bitmap without requiring a display.
/// </summary>
public static class ScreenshotCapture
{
    /// <summary>
    /// Capture a form as a PNG byte array (client area, pixel coords == control
    /// client coords, i.e. ControlRect.AbsoluteBounds). Works headlessly via
    /// DrawToBitmap, which re-renders only VISIBLE controls — previously a manual
    /// re-render drew text-only content with every hidden tab page stacked on top.
    /// </summary>
    public static byte[] CaptureForm(Form form)
    {
        // DrawToBitmap paints a window that has been shown; an un-shown form captures
        // blank. The old hand-drawn renderer did not need this, so keep the API working
        // by showing briefly (restored afterwards).
        var wasVisible = form.Visible;
        if (!wasVisible)
        {
            form.Show();
            Application.DoEvents();
        }

        using var full = new Bitmap(form.Width, form.Height, PixelFormat.Format32bppArgb);
        form.DrawToBitmap(full, new Rectangle(0, 0, form.Width, form.Height));
        if (!wasVisible)
            form.Hide();

        // Crop off the title bar/borders so the bitmap starts at the client origin.
        var clientScreen = form.RectangleToScreen(form.ClientRectangle);
        var origin = new Point(clientScreen.X - form.Bounds.X, clientScreen.Y - form.Bounds.Y);
        if (origin.X < 0 || origin.Y < 0 ||
            origin.X + form.ClientRectangle.Width > full.Width ||
            origin.Y + form.ClientRectangle.Height > full.Height)
        {
            return BitmapToPng(full); // unexpected window geometry — keep the full capture
        }

        using var client = new Bitmap(form.ClientRectangle.Width, form.ClientRectangle.Height,
            PixelFormat.Format32bppArgb);
        using (var g = Graphics.FromImage(client))
            g.DrawImage(full,
                new Rectangle(0, 0, client.Width, client.Height),
                new Rectangle(origin.X, origin.Y, client.Width, client.Height),
                GraphicsUnit.Pixel);

        return BitmapToPng(client);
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

        var p1 = Snapshot.SnapshotTester.GetBgra(bmp1);
        var p2 = Snapshot.SnapshotTester.GetBgra(bmp2);
        int diffPixels = 0;
        for (int i = 0; i < p1.Length; i += 4)
            if (p1[i] != p2[i] || p1[i + 1] != p2[i + 1] || p1[i + 2] != p2[i + 2] || p1[i + 3] != p2[i + 3])
                diffPixels++;

        return (double)diffPixels / (bmp1.Width * bmp1.Height);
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

        int w = bmp1.Width, h = bmp1.Height;
        var p1 = Snapshot.SnapshotTester.GetBgra(bmp1);
        var p2 = Snapshot.SnapshotTester.GetBgra(bmp2);
        var differs = new bool[w * h];
        for (int i = 0; i < differs.Length; i++)
        {
            int j = i * 4;
            differs[i] = p1[j] != p2[j] || p1[j + 1] != p2[j + 1] || p1[j + 2] != p2[j + 2] || p1[j + 3] != p2[j + 3];
        }

        var diffRegions = new List<Rectangle>();
        var visited = new bool[w, h];

        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                if (visited[x, y] || !differs[y * w + x]) continue;

                // Start of a new diff region — flood fill
                var region = FloodFillDiffRegion(differs, w, h, x, y, visited);
                if (!region.IsEmpty)
                    diffRegions.Add(region);
            }
        }

        return diffRegions;
    }

    private static Rectangle FloodFillDiffRegion(bool[] differs, int width, int height,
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
            foreach (var (nx, ny) in GetNeighbors(x, y, width, height))
            {
                if (visited[nx, ny]) continue;
                if (!differs[ny * width + nx]) continue;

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
