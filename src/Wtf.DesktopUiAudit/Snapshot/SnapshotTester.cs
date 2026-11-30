using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Wtf.DesktopUiAudit.Snapshot;

/// <summary>
/// Snapshot tester — captures, compares, and updates visual baselines.
/// Uses System.Drawing (project is Windows-only via UseWindowsForms).
/// </summary>
public static class SnapshotTester
{
    private const string BaselinesDirName = ".layoutguard/baselines";
    private const string DiffsDirName = ".layoutguard/diffs";

    /// <summary>Where <see cref="CaptureBaseline"/> stores (and callers read) the baseline PNG.</summary>
    public static string GetBaselinePath(string formName, string baselineDir) =>
        Path.Combine(baselineDir, BaselinesDirName, $"{SanitizeName(formName)}.png");

    public static (string baselinePath, byte[] imageBytes) CaptureBaseline(byte[] imageBytes, string formName, string baselineDir)
    {
        var filePath = GetBaselinePath(formName, baselineDir);
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        File.WriteAllBytes(filePath, imageBytes);
        return (filePath, imageBytes);
    }

    public static SnapshotComparison Compare(string formName, byte[] baselineBytes, byte[] currentBytes, double tolerance = 0.01)
    {
        using var baseline = new Bitmap(new MemoryStream(baselineBytes));
        using var current = new Bitmap(new MemoryStream(currentBytes));

        if (baseline.Width != current.Width || baseline.Height != current.Height)
        {
            return new SnapshotComparison
            {
                FormName = formName,
                Passed = false,
                MismatchReason = "Size mismatch",
                BaselineSize = $"{baseline.Width}x{baseline.Height}",
                CurrentSize = $"{current.Width}x{current.Height}",
                DiffBytes = null
            };
        }

        var (mismatchedPixels, diffBytes) = ComputePixelDiff(baseline, current, tolerance);

        if (mismatchedPixels == 0)
        {
            return new SnapshotComparison { FormName = formName, Passed = true };
        }

        var dir = Path.Combine(BaselinesDirName, DiffsDirName);
        Directory.CreateDirectory(dir);
        var fileName = $"{SanitizeName(formName)}_diff_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.png";
        var diffPath = Path.Combine(dir, fileName);
        File.WriteAllBytes(diffPath, diffBytes);

        var totalPixels = baseline.Width * baseline.Height;
        var diffRatio = (double)mismatchedPixels / totalPixels;

        return new SnapshotComparison
        {
            FormName = formName,
            Passed = false,
            MismatchReason = $"Pixel diff: {mismatchedPixels}/{totalPixels} pixels ({diffRatio:P1})",
            BaselineSize = $"{baseline.Width}x{baseline.Height}",
            CurrentSize = $"{current.Width}x{current.Height}",
            DiffPath = diffPath,
            DiffBytes = diffBytes
        };
    }

    public static string UpdateBaseline(byte[] imageBytes, string formName, string baselineDir)
    {
        return CaptureBaseline(imageBytes, formName, baselineDir).baselinePath;
    }

    public static bool HasBaseline(string formName, string basePath)
    {
        var dir = Path.Combine(basePath, BaselinesDirName);
        var fileName = $"{SanitizeName(formName)}.png";
        return File.Exists(Path.Combine(dir, fileName));
    }

    public static List<string> ListBaselines(string basePath)
    {
        var dir = Path.Combine(basePath, BaselinesDirName);
        if (!Directory.Exists(dir))
            return new List<string>();
        return Directory.GetFiles(dir, "*.png").Select(Path.GetFileNameWithoutExtension).ToList();
    }

    // LockBits instead of GetPixel: a 4K screenshot would take minutes per pixel loop.
    // BGRA byte order matches PixelFormat.Format32bppArgb.
    private static (int mismatched, byte[] diffBytes) ComputePixelDiff(Bitmap baseline, Bitmap current, double tolerance)
    {
        int w = baseline.Width, h = baseline.Height;
        var bp = GetBgra(baseline);
        var cp = GetBgra(current);
        var diff = new byte[bp.Length];
        int mismatched = 0;
        int limit = (int)(255 * tolerance); // pixel diffs are integers: d > x ≡ d > floor(x)

        for (int i = 0; i < bp.Length; i += 4)
        {
            if (Math.Abs(bp[i] - cp[i]) > limit || Math.Abs(bp[i + 1] - cp[i + 1]) > limit ||
                Math.Abs(bp[i + 2] - cp[i + 2]) > limit || Math.Abs(bp[i + 3] - cp[i + 3]) > limit)
            {
                mismatched++;
                diff[i] = 0; diff[i + 1] = 0; diff[i + 2] = 255; diff[i + 3] = 200; // red overlay
            }
            else
            {
                Array.Copy(cp, i, diff, i, 4);
            }
        }

        using var diffBmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
        var rect = new Rectangle(0, 0, w, h);
        var data = diffBmp.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < h; y++)
                Marshal.Copy(diff, y * w * 4, IntPtr.Add(data.Scan0, y * data.Stride), w * 4);
        }
        finally
        {
            diffBmp.UnlockBits(data);
        }

        using var ms = new MemoryStream();
        diffBmp.Save(ms, ImageFormat.Png);
        return (mismatched, ms.ToArray());
    }

    internal static byte[] GetBgra(Bitmap bmp)
    {
        int w = bmp.Width, h = bmp.Height;
        var pixels = new byte[w * h * 4];
        var rect = new Rectangle(0, 0, w, h);
        var data = bmp.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
        try
        {
            for (int y = 0; y < h; y++)
                Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), pixels, y * w * 4, w * 4);
        }
        finally
        {
            bmp.UnlockBits(data);
        }
        return pixels;
    }

    private static string SanitizeName(string name)
    {
        // dots are kept: tab-suffixed baselines are "<Form>.<page>"
        return new string(name.Where(c => char.IsLetterOrDigit(c) || c == '_' || c == '.').ToArray()).Replace(" ", "_");
    }
}

/// <summary>
/// Result of a snapshot comparison.
/// </summary>
public sealed class SnapshotComparison
{
    public string FormName { get; internal set; } = "";
    public bool Passed { get; internal set; }
    public string? MismatchReason { get; internal set; }
    public string? BaselineSize { get; internal set; }
    public string? CurrentSize { get; internal set; }
    public string? DiffPath { get; internal set; }
    public byte[]? DiffBytes { get; internal set; }
}
