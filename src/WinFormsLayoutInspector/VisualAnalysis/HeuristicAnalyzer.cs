using System.Windows.Forms;

namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// Orchestrator for heuristic visual analysis.
/// Runs all heuristic analyzers and collects results.
/// </summary>
public static class HeuristicAnalyzer
{
    /// <summary>
    /// Run all heuristic visual analysis checks on a form screenshot.
    /// </summary>
    /// <param name="screenshotBytes">PNG screenshot bytes from ScreenshotCapture.CaptureForm.</param>
    /// <param name="controls">Control snapshot list from ControlWalker.</param>
    /// <param name="formSize">Form dimensions.</param>
    /// <param name="dpiX">X DPI of the display.</param>
    /// <param name="dpiY">Y DPI of the display.</param>
    /// <param name="config">Visual analysis configuration.</param>
    /// <param name="cancellationToken">Optional cancellation token.</param>
    /// <returns>Analysis results containing detected visual issues.</returns>
    public static VisualAnalysisResult Analyze(
        byte[] screenshotBytes,
        IReadOnlyList<ControlRect> controls,
        Size formSize,
        float dpiX = 96f,
        float dpiY = 96f,
        VisualAnalysisConfig? config = null,
        CancellationToken cancellationToken = default)
    {
        config ??= new VisualAnalysisConfig();

        if (!config.Enabled)
            return new VisualAnalysisResult();

        config.Heuristic ??= new HeuristicConfig();

        if (screenshotBytes is null || screenshotBytes.Length == 0)
            return new VisualAnalysisResult();

        var result = new VisualAnalysisResult();
        var screenshot = ScreenshotImage.FromBytes(screenshotBytes);

        var visualContext = new VisualContext(
            screenshot,
            controls,
            formSize,
            dpiX,
            dpiY,
            screenshotBytes,
            config);

        // Run analyzers in sequence (can be parallelized if needed)
        var analyzers = new Func<VisualContext, List<VisualIssue>>[]
        {
            ctx => EmptyAreaAnalyzer.Analyze(ctx),
            ctx => TextOverflowAnalyzer.Analyze(ctx),
            ctx => AlignmentAnalyzer.Analyze(ctx),
            ctx => ColorAnalyzer.Analyze(ctx),
            ctx => ClippingAnalyzer.Analyze(ctx),
            ctx => DensityAnalyzer.Analyze(ctx)
        };

        foreach (var analyzer in analyzers)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            try
            {
                var issues = analyzer(visualContext);
                result.AddRange(issues);
            }
            catch (Exception ex)
            {
                // Analyzer failure does not break the whole pipeline
                result.Add(VisualIssue.Create(
                    ruleId: "VIS_ERROR",
                    ruleName: "AnalyzerError",
                    severity: Severity.Info,
                    detail: $"Visual analyzer failed: {ex.Message}"));
            }
        }

        screenshot.Dispose();
        return result;
    }

    /// <summary>
    /// Quick analysis — runs only the fast checks (empty area, density).
    /// Suitable for real-time watch mode.
    /// </summary>
    public static VisualAnalysisResult QuickAnalyze(
        byte[] screenshotBytes,
        IReadOnlyList<ControlRect> controls,
        Size formSize,
        VisualAnalysisConfig? config = null)
    {
        config ??= new VisualAnalysisConfig();
        config.Heuristic = config.Heuristic ?? new HeuristicConfig();

        using var screenshot = ScreenshotImage.FromBytes(screenshotBytes);
        var visualContext = new VisualContext(
            screenshot,
            controls,
            formSize,
            96f,
            96f,
            screenshotBytes,
            config);

        var result = new VisualAnalysisResult();
        result.AddRange(EmptyAreaAnalyzer.Analyze(visualContext));
        result.AddRange(DensityAnalyzer.Analyze(visualContext));
        return result;
    }
}
