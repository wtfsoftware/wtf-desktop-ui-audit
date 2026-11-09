using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Generates test PNG images as byte arrays for visual analyzer tests.
/// Uses System.Drawing (available via UseWindowsForms in the test project).
/// </summary>
public static class TestImageHelper
{
    public static byte[] WhiteCanvas(int width = 500, int height = 400)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        return ToPngBytes(bmp);
    }

    public static byte[] CanvasWithWhiteBand(int width = 500, int height = 400, int bandLeft = 100)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(180, 180, 180));
        g.Clear(Color.FromArgb(250, 250, 250));
        return ToPngBytes(bmp);
    }

    public static byte[] HalfWhiteHalfGray(int width = 500, int height = 400)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        var rightX = width / 2;
        using var brush = new SolidBrush(Color.FromArgb(250, 250, 250));
        g.FillRectangle(brush, rightX, 0, width - rightX, height);
        return ToPngBytes(bmp);
    }

    public static byte[] RedRectangleOnWhite(int width = 500, int height = 400)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        using var brush = new SolidBrush(Color.FromArgb(200, 0, 0));
        g.FillRectangle(brush, 200, 150, 100, 100);
        return ToPngBytes(bmp);
    }

    public static byte[] BlackRectangleOnWhite(int width = 500, int height = 400)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        using var brush = new SolidBrush(Color.Black);
        g.FillRectangle(brush, 100, 100, width - 200, height - 200);
        return ToPngBytes(bmp);
    }

    public static byte[] BrightVsDark(int width = 500, int height = 400)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(248, 248, 248));
        using var brush = new SolidBrush(Color.FromArgb(20, 20, 20));
        g.FillRectangle(brush, width / 2, 0, width / 2, height);
        return ToPngBytes(bmp);
    }

    public static byte[] ColorfulDots(int width = 500, int height = 400, int dotCount = 20)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        var rnd = new Random(42);
        for (int i = 0; i < dotCount; i++)
        {
            using var brush = new SolidBrush(Color.FromArgb(
                rnd.Next(50, 200), rnd.Next(50, 200), rnd.Next(50, 200)));
            var x = rnd.Next(10, width - 30);
            var y = rnd.Next(10, height - 30);
            g.FillRectangle(brush, x, y, 20, 20);
        }
        return ToPngBytes(bmp);
    }

    public static byte[] LargeEmptyRegion(int width = 500, int height = 400, double emptyRatio = 0.2)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        var emptyW = (int)(width * emptyRatio);
        g.Clear(Color.FromArgb(240, 240, 240));
        using var brush = new SolidBrush(Color.FromArgb(248, 248, 248));
        g.FillRectangle(brush, width - emptyW, 0, emptyW, height);
        return ToPngBytes(bmp);
    }

    public static byte[] SmallEmptyRegion(int width = 500, int height = 400, double emptyRatio = 0.05)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        var emptyW = (int)(width * emptyRatio);
        g.Clear(Color.FromArgb(240, 240, 240));
        using var brush = new SolidBrush(Color.FromArgb(248, 248, 248));
        g.FillRectangle(brush, width - emptyW, 0, emptyW, height);
        return ToPngBytes(bmp);
    }

    public static byte[] HighDensity(int width = 500, int height = 400)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(240, 240, 240));
        var rnd = new Random(99);
        for (int i = 0; i < 200; i++)
        {
            using var brush = new SolidBrush(Color.FromArgb(
                rnd.Next(30, 200), rnd.Next(30, 200), rnd.Next(30, 200)));
            var x = rnd.Next(0, width - 25);
            var y = rnd.Next(0, height - 25);
            g.FillRectangle(brush, x, y, rnd.Next(10, 25), rnd.Next(10, 25));
        }
        return ToPngBytes(bmp);
    }

    public static byte[] LowDensity(int width = 500, int height = 400)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        using var brush = new SolidBrush(Color.Black);
        g.FillRectangle(brush, 20, 20, 40, 40);
        return ToPngBytes(bmp);
    }

    public static byte[] SaturatedRegion(int width = 500, int height = 400)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        using var brush = new SolidBrush(Color.FromArgb(255, 0, 255));
        g.FillRectangle(brush, 50, 50, 200, 200);
        return ToPngBytes(bmp);
    }

    public static byte[] BlackCanvas(int width = 500, int height = 400)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.Black);
        return ToPngBytes(bmp);
    }

    public static byte[] SlightlyDifferentWhite(int width = 500, int height = 400, int variation = 5)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        var noise = new Random(123);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var delta = noise.Next(-variation, variation + 1);
                var c = Color.FromArgb(255, 255, 255);
                var r = Math.Max(0, Math.Min(255, c.R + delta));
                var g2 = Math.Max(0, Math.Min(255, c.G + delta));
                var b = Math.Max(0, Math.Min(255, c.B + delta));
                g.FillRectangle(new SolidBrush(Color.FromArgb(r, g2, b)), x, y, 1, 1);
            }
        }
        return ToPngBytes(bmp);
    }

    public static byte[] NoisyWhite(int width = 500, int height = 400, int noiseLevel = 30)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.White);
        var noise = new Random(456);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var delta = noise.Next(-noiseLevel, noiseLevel + 1);
                var c = Color.FromArgb(255, 255, 255);
                var r = Math.Max(0, Math.Min(255, c.R + delta));
                var g2 = Math.Max(0, Math.Min(255, c.G + delta));
                var b2 = Math.Max(0, Math.Min(255, c.B + delta));
                g.FillRectangle(new SolidBrush(Color.FromArgb(r, g2, b2)), x, y, 1, 1);
            }
        }
        return ToPngBytes(bmp);
    }

    private static byte[] ToPngBytes(Bitmap bmp)
    {
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    public static byte[] ColorCanvas(Color color, int width = 500, int height = 400)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(color);
        return ToPngBytes(bmp);
    }

    public static byte[] GrayCanvas(int r, int g, int b, int width = 500, int height = 400)
    {
        width = Math.Max(1, width);
        height = Math.Max(1, height);
        using var bmp = new Bitmap(width, height);
        using var g2 = Graphics.FromImage(bmp);
        g2.Clear(Color.FromArgb(r, g, b));
        return ToPngBytes(bmp);
    }

    public static byte[] CanvasWithDarkBand(int width = 500, int height = 400, int bandLeft = 100)
    {
        using var bmp = new Bitmap(width, height);
        using var g = Graphics.FromImage(bmp);
        g.Clear(Color.FromArgb(250, 250, 250));
        using var brush = new SolidBrush(Color.FromArgb(20, 20, 20));
        g.FillRectangle(brush, 0, 0, bandLeft, height);
        return ToPngBytes(bmp);
    }
}
