using System.Windows.Forms;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector;

/// <summary>
/// MSTest / NUnit / xUnit fluent assertions for layout testing.
/// Usage: using var form = new MainForm(); form.CheckLayout();
/// </summary>
public static class LayoutExtensions
{
    /// <summary>
    /// Check layout and assert no errors or warnings.
    /// </summary>
    public static LayoutReport CheckLayout(this Form form)
    {
        return LayoutChecker.Check(form);
    }

    /// <summary>
    /// Check layout type parameter and assert no errors or warnings.
    /// </summary>
    public static LayoutReport CheckLayout<T>() where T : Form, new()
    {
        return LayoutChecker.Check<T>();
    }

    /// <summary>
    /// Check layout with only Error-level issues allowed.
    /// </summary>
    public static LayoutReport PassLayout(this Form form)
    {
        var report = LayoutChecker.Check(form);
        report.AssertPass();
        return report;
    }

    /// <summary>
    /// Check layout type parameter with only Error-level issues allowed.
    /// </summary>
    public static LayoutReport PassLayout<T>() where T : Form, new()
    {
        var report = LayoutChecker.Check<T>();
        report.AssertPass();
        return report;
    }

    /// <summary>
    /// Check layout with only Error-level issues (allow warnings).
    /// </summary>
    public static LayoutReport PassLayoutWithoutErrors(this Form form)
    {
        var report = LayoutChecker.Check(form);
        if (report.HasErrors)
            throw new LayoutAssertException($"Layout has {report.ErrorCount} error(s)", report.Issues.Where(i => i.Severity == Severity.Error).ToList());
        return report;
    }

    /// <summary>
    /// Check layout with custom rules.
    /// </summary>
    public static LayoutReport CheckLayoutWith(this Form form, Action<RuleRegistry> configureRules)
    {
        return LayoutChecker.CheckWithRules(form, configureRules);
    }

    /// <summary>
    /// Check layout type parameter with custom rules.
    /// </summary>
    public static LayoutReport CheckLayoutWith<T>(this Form _, Action<RuleRegistry> configureRules) where T : Form, new()
    {
        return LayoutChecker.CheckWithRules<T>(configureRules);
    }

    /// <summary>
    /// Capture screenshot baseline for visual regression.
    /// </summary>
    public static void CaptureBaseline(this Form form, string name, string? baselineDir = null)
    {
        baselineDir ??= ".winformslint/baselines";
        var png = ScreenshotCapture.CaptureForm(form);
        var filePath = Path.Combine(baselineDir, $"{name}.png");
        ScreenshotCapture.Save(png, filePath);
    }

    /// <summary>
    /// Compare against screenshot baseline.
    /// </summary>
    public static void MatchBaseline(this Form form, string name, string? baselineDir = null, double tolerance = 0.01)
    {
        baselineDir ??= ".winformslint/baselines";
        var filePath = Path.Combine(baselineDir, $"{name}.png");

        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Baseline not found: {filePath}. Run CaptureBaseline first.", filePath);

        var baseline = File.ReadAllBytes(filePath);
        var current = ScreenshotCapture.CaptureForm(form);
        var diff = ScreenshotCapture.Compare(baseline, current);

        if (diff > tolerance)
            throw new LayoutAssertException(
                $"Visual regression: {diff:P1} pixel difference (tolerance: {tolerance:P1})." +
                $"Baseline: {filePath}",
                Array.Empty<LayoutIssue>());
    }

    /// <summary>
    /// Access layout report controls for custom assertions.
    /// </summary>
    public static IReadOnlyList<ControlRect> GetControlSnapshots(this Form form)
    {
        var report = LayoutChecker.Check(form);
        return report.Controls;
    }

    /// <summary>
    /// Get layout report for a form type.
    /// </summary>
    public static LayoutReport GetLayoutReport<T>() where T : Form, new()
    {
        return LayoutChecker.Check<T>();
    }
}
