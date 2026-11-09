using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// Bitmap wrapper for image analysis operations.
/// Uses System.Drawing (already available via UseWindowsForms) for compatibility.
/// </summary>
public sealed class ScreenshotImage : IDisposable
{
    private Bitmap? _bitmap;
    private bool _disposed;

    public int Width => _bitmap?.Width ?? 0;
    public int Height => _bitmap?.Height ?? 0;

    public static ScreenshotImage FromBytes(byte[] pngBytes)
    {
        var bmp = new Bitmap(new MemoryStream(pngBytes));
        return new ScreenshotImage(bmp);
    }

    public static ScreenshotImage FromFilePath(string path)
    {
        var bmp = new Bitmap(path);
        return new ScreenshotImage(bmp);
    }

    private ScreenshotImage(Bitmap bitmap)
    {
        _bitmap = bitmap;
    }

    public Color GetPixel(int x, int y)
    {
        if (_disposed || _bitmap == null) return default;
        if (x < 0 || x >= Width || y < 0 || y >= Height)
            throw new ArgumentOutOfRangeException(nameof(x), $"Pixel ({x},{y}) is outside the {Width}x{Height} image.");
        return _bitmap.GetPixel(x, y);
    }

    public Color GetBackgroundColor()
    {
        return GetPixel(0, 0);
    }

    public List<Rect> FindHomogeneousRegions(double threshold = 15.0, double minAreaRatio = 0.01)
    {
        var regions = new List<Rect>();
        if (_bitmap == null || Width == 0 || Height == 0) return regions;

        var visited = new bool[Width, Height];
        var bg = GetBackgroundColor();
        var minArea = (int)(_bitmap.Width * _bitmap.Height * minAreaRatio);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (visited[x, y]) continue;
                var color = GetPixel(x, y);
                if (ColorDistance(color, bg) < threshold) continue;

                var region = FloodFillRegion(x, y, color, threshold, visited);
                if (!region.IsEmpty && region.GetArea() >= minArea)
                    regions.Add(region);
            }
        }

        return regions;
    }

    public List<Rect> FindNonBackgroundRegions(double threshold = 15.0, double minAreaRatio = 0.001)
    {
        var regions = new List<Rect>();
        if (_bitmap == null || Width == 0 || Height == 0) return regions;

        var visited = new bool[Width, Height];
        var bg = GetBackgroundColor();
        var minArea = (int)(_bitmap.Width * _bitmap.Height * minAreaRatio);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (visited[x, y]) continue;
                var color = GetPixel(x, y);

                if (ColorDistance(color, bg) < threshold)
                {
                    FloodFillSkip(x, y, bg, threshold, visited);
                    continue;
                }

                var region = FloodFillRegion(x, y, color, threshold, visited);
                if (!region.IsEmpty && region.GetArea() >= minArea)
                    regions.Add(region);
            }
        }

        return regions;
    }

    public List<Rect> FindEdges(int lowThreshold = 20, int highThreshold = 100)
    {
        if (_bitmap == null || Width == 0 || Height == 0) return new List<Rect>();

        var edges = new bool[Width, Height];
        for (int y = 1; y < Height - 1; y++)
        {
            for (int x = 1; x < Width - 1; x++)
            {
                var gx = Math.Abs(ColorIntensity(GetPixel(x - 1, y)) - ColorIntensity(GetPixel(x + 1, y)));
                var gy = Math.Abs(ColorIntensity(GetPixel(x, y - 1)) - ColorIntensity(GetPixel(x, y + 1)));
                if (gx > highThreshold || gy > highThreshold) edges[x, y] = true;
                else if (gx > lowThreshold && gy > lowThreshold) edges[x, y] = true;
            }
        }

        return MergeEdgeRegions(edges);
    }

    public string OcrText(Rect? region = null)
    {
        try
        {
            var bmp = ToBitmap(region);
            return TesseractOcr.ExtractText(bmp);
        }
        catch { return ""; }
    }

    public byte[] ToPngBytes()
    {
        if (_bitmap == null) return Array.Empty<byte>();
        using var ms = new MemoryStream();
        _bitmap.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    public void Save(string outputPath)
    {
        if (_bitmap == null) return;
        Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? ".");
        _bitmap.Save(outputPath, ImageFormat.Png);
    }

    private Rect FloodFillRegion(int startX, int startY, Color seedColor, double threshold, bool[,] visited)
    {
        var queue = new Queue<(int x, int y)>();
        queue.Enqueue((startX, startY));
        visited[startX, startY] = true;

        int minX = startX, maxX = startX, minY = startY, maxY = startY;

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            minX = Math.Min(minX, x); maxX = Math.Max(maxX, x);
            minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);

            foreach (var (nx, ny) in GetNeighbors(x, y))
            {
                if (visited[nx, ny]) continue;
                visited[nx, ny] = true;
                if (ColorDistance(GetPixel(nx, ny), seedColor) < threshold)
                    queue.Enqueue((nx, ny));
            }
        }

        return new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1);
    }

    private void FloodFillSkip(int startX, int startY, Color seedColor, double threshold, bool[,] visited)
    {
        var queue = new Queue<(int x, int y)>();
        queue.Enqueue((startX, startY));
        visited[startX, startY] = true;

        while (queue.Count > 0)
        {
            var (x, y) = queue.Dequeue();
            foreach (var (nx, ny) in GetNeighbors(x, y))
            {
                if (visited[nx, ny]) continue;
                visited[nx, ny] = true;
                if (ColorDistance(GetPixel(nx, ny), seedColor) < threshold)
                    queue.Enqueue((nx, ny));
            }
        }
    }

    private List<Rect> MergeEdgeRegions(bool[,] edges)
    {
        var regions = new List<Rect>();
        var visited = new bool[Width, Height];

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (visited[x, y] || !edges[x, y]) continue;
                var queue = new Queue<(int x, int y)>();
                queue.Enqueue((x, y));
                visited[x, y] = true;

                int minX = x, maxX = x, minY = y, maxY = y;
                while (queue.Count > 0)
                {
                    var (cx, cy) = queue.Dequeue();
                    minX = Math.Min(minX, cx); maxX = Math.Max(maxX, cx);
                    minY = Math.Min(minY, cy); maxY = Math.Max(maxY, cy);

                    foreach (var (nx, ny) in GetNeighbors(cx, cy))
                    {
                        if (visited[nx, ny] || !edges[nx, ny]) continue;
                        visited[nx, ny] = true;
                        queue.Enqueue((nx, ny));
                    }
                }

                if (maxX - minX > 0 || maxY - minY > 0)
                    regions.Add(new Rect(minX, minY, maxX - minX + 1, maxY - minY + 1));
            }
        }

        return regions;
    }

    private static int ColorIntensity(Color c) => (int)(0.299 * c.R + 0.587 * c.G + 0.114 * c.B);

    private static double ColorDistance(Color a, Color b)
    {
        var dr = a.R - b.R;
        var dg = a.G - b.G;
        var db = a.B - b.B;
        return Math.Sqrt(dr * dr + dg * dg + db * db);
    }

    private IEnumerable<(int x, int y)> GetNeighbors(int x, int y)
    {
        if (x > 0) yield return (x - 1, y);
        if (x < Width - 1) yield return (x + 1, y);
        if (y > 0) yield return (x, y - 1);
        if (y < Height - 1) yield return (x, y + 1);
    }

    private Bitmap ToBitmap(Rect? region = null)
    {
        if (_bitmap == null) return new Bitmap(1, 1);
        var r = region.GetValueOrDefault(new Rect(0, 0, Width, Height));
        var crop = new Bitmap(r.Width, r.Height);
        using var g = Graphics.FromImage(crop);
        g.DrawImage(_bitmap, new Rectangle(0, 0, r.Width, r.Height), r.X, r.Y, r.Width, r.Height, GraphicsUnit.Pixel);
        return crop;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _bitmap?.Dispose();
        _bitmap = null;
        _disposed = true;
    }
}
