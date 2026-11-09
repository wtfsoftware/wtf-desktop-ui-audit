using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;

namespace WinFormsLayoutInspector.Snapshot;

/// <summary>
/// Snapshot tester — captures, compares, and updates visual baselines.
/// </summary>
public static class SnapshotTester
{
    private const string BaselinesDirName = ".winformslint/baselines";
    private const string DiffsDirName = ".winformslint/diffs";

    public static (string baselinePath, byte[] imageBytes) CaptureBaseline(byte[] imageBytes, string formName, string baselineDir)
    {
        var dir = Path.Combine(baselineDir, BaselinesDirName);
        Directory.CreateDirectory(dir);
        var fileName = $"{SanitizeName(formName)}.png";
        var filePath = Path.Combine(dir, fileName);
        File.WriteAllBytes(filePath, imageBytes);
        return (filePath, imageBytes);
    }

    public static SnapshotComparison Compare(string formName, byte[] baselineBytes, byte[] currentBytes, double tolerance = 0.01)
    {
        using var baseline = SixLabors.ImageSharp.Image.Load<Rgba32>(baselineBytes);
        using var current = SixLabors.ImageSharp.Image.Load<Rgba32>(currentBytes);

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

        var (pass, diffBytes) = ComputePixelDiff(baselineBytes, currentBytes, tolerance);

        if (pass)
        {
            return new SnapshotComparison { FormName = formName, Passed = true };
        }

        var dir = Path.Combine(BaselinesDirName, DiffsDirName);
        Directory.CreateDirectory(dir);
        var fileName = $"{SanitizeName(formName)}_diff_{DateTimeOffset.UtcNow:yyyyMMddHHmmss}.png";
        var diffPath = Path.Combine(dir, fileName);
        File.WriteAllBytes(diffPath, diffBytes);

        var mismatchedPixels = CountMismatchedPixels(baselineBytes, currentBytes, tolerance);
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

    private static (bool pass, byte[] diffBytes) ComputePixelDiff(byte[] baselineBytes, byte[] currentBytes, double tolerance)
    {
        using var baseline = SixLabors.ImageSharp.Image.Load<Rgba32>(baselineBytes);
        using var current = SixLabors.ImageSharp.Image.Load<Rgba32>(currentBytes);
        var diffImage = new SixLabors.ImageSharp.Image<Rgba32>(baseline.Width, baseline.Height);
        long mismatchedCount = 0;

        for (int y = 0; y < baseline.Height; y++)
        {
            for (int x = 0; x < baseline.Width; x++)
            {
                var b = baseline[x, y];
                var c = current[x, y];
                if (Math.Abs(b.R - c.R) > 255 * tolerance || Math.Abs(b.G - c.G) > 255 * tolerance ||
                    Math.Abs(b.B - c.B) > 255 * tolerance || Math.Abs(b.A - c.A) > 255 * tolerance)
                {
                    mismatchedCount++;
                    diffImage[x, y] = new Rgba32(255, 0, 0, 200);
                }
                else
                {
                    diffImage[x, y] = c;
                }
            }
        }

        byte[] diffBytes;
        using var ms = new MemoryStream();
        diffImage.SaveAsPng(ms);
        diffBytes = ms.ToArray();
        return (mismatchedCount == 0, diffBytes);
    }

    private static int CountMismatchedPixels(byte[] baselineBytes, byte[] currentBytes, double tolerance)
    {
        using var baseline = SixLabors.ImageSharp.Image.Load<Rgba32>(baselineBytes);
        using var current = SixLabors.ImageSharp.Image.Load<Rgba32>(currentBytes);
        int count = 0;
        for (int y = 0; y < baseline.Height; y++)
        {
            for (int x = 0; x < baseline.Width; x++)
            {
                var b = baseline[x, y];
                var c = current[x, y];
                if (Math.Abs(b.R - c.R) > 255 * tolerance || Math.Abs(b.G - c.G) > 255 * tolerance ||
                    Math.Abs(b.B - c.B) > 255 * tolerance || Math.Abs(b.A - c.A) > 255 * tolerance)
                {
                    count++;
                }
            }
        }
        return count;
    }

    private static string SanitizeName(string name)
    {
        return new string(name.Where(c => char.IsLetterOrDigit(c) || c == '_').ToArray()).Replace(" ", "_");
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
