using System.Windows;
using System.Windows.Controls;
using SWRect = System.Windows.Rect;
using WinFormsLayoutInspector.Headless.Rules;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector;

/// <summary>
/// Public API for headless WPF layout checking.
/// Creates a WPF Window/UserControl headlessly, walks the visual tree,
/// and runs layout accessibility rules via the shared RuleEngine.
/// </summary>
public static class WpfInspector
{
    private const int DefaultStartupDelayMs = 200;
    private const int DefaultTimeoutSeconds = 30;
    private const float DefaultDpiX = 96f;
    private const float DefaultDpiY = 96f;

    /// <summary>
    /// Check a WPF Window using default settings.
    /// </summary>
    public static LayoutReport CheckWindow(Window window, int? startupDelayMs = null, int? timeoutSeconds = null)
    {
        return CheckWindowAsync(window, startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a WPF UserControl using default settings.
    /// </summary>
    public static LayoutReport CheckUserControl(ContentControl control, int? startupDelayMs = null, int? timeoutSeconds = null)
    {
        return CheckUserControlAsync(control, startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a WPF Window async using default settings.
    /// </summary>
    public static async Task<LayoutReport> CheckWindowAsync(Window window, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        var resultTcs = new TaskCompletionSource<LayoutReport>();
        var exceptionTcs = new TaskCompletionSource<Exception>();

        if (window is null)
        {
            exceptionTcs.TrySetResult(new ArgumentNullException(nameof(window)));
            throw exceptionTcs.Task.Result;
        }

        Thread thread = new Thread(() =>
        {
            try
            {
                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                Thread.Sleep(startupDelayMs);

                List<WpfControlRect> wpfRects = WpfWalker.Walk(window);
                var controls = ConvertToControlRects(wpfRects);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                var registry = CreateDefaultRegistry();
                var context = new RuleContext(controls, GetFormSize(window), DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
                var issues = registry.Execute(context);

                resultTcs.SetResult(new LayoutReport(issues, controls));
            }
            catch (Exception ex)
            {
                exceptionTcs.TrySetResult(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Name = $"WpfInspector-{window.GetType().Name}";
        thread.Start();

        var completed = await WaitForAny(resultTcs.Task, exceptionTcs.Task, timeoutSeconds).ConfigureAwait(false);
        if (completed == exceptionTcs.Task)
            throw await exceptionTcs.Task.ConfigureAwait(false);
        return resultTcs.Task.Result!;
    }

    /// <summary>
    /// Check a WPF UserControl async using default settings.
    /// </summary>
    public static async Task<LayoutReport> CheckUserControlAsync(ContentControl control, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        var resultTcs = new TaskCompletionSource<LayoutReport>();
        var exceptionTcs = new TaskCompletionSource<Exception>();

        if (control is null)
        {
            exceptionTcs.TrySetResult(new ArgumentNullException(nameof(control)));
            throw exceptionTcs.Task.Result;
        }

        Thread thread = new Thread(() =>
        {
            try
            {
                control.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                control.Arrange(new SWRect(control.DesiredSize));

                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                Thread.Sleep(startupDelayMs);

                List<WpfControlRect> wpfRects = WpfWalker.Walk(control);
                var controls = ConvertToControlRects(wpfRects);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                var registry = CreateDefaultRegistry();
                var context = new RuleContext(controls, GetFormSize(control), DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
                var issues = registry.Execute(context);

                resultTcs.SetResult(new LayoutReport(issues, controls));
            }
            catch (Exception ex)
            {
                exceptionTcs.TrySetResult(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        var completed = await WaitForAny(resultTcs.Task, exceptionTcs.Task, timeoutSeconds).ConfigureAwait(false);
        if (completed == exceptionTcs.Task)
            throw await exceptionTcs.Task.ConfigureAwait(false);
        return resultTcs.Task.Result!;
    }

    /// <summary>
    /// Check a WPF control using custom rules.
    /// </summary>
    public static LayoutReport CheckWithRules(ContentControl control, Action<RuleRegistry> configureRules, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        return CheckWithRulesAsync(control, configureRules, startupDelayMs, timeoutSeconds).GetAwaiter().GetResult();
    }

    public static async Task<LayoutReport> CheckWithRulesAsync(ContentControl control, Action<RuleRegistry> configureRules, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        var resultTcs = new TaskCompletionSource<LayoutReport>();
        var exceptionTcs = new TaskCompletionSource<Exception>();

        if (control is null)
        {
            exceptionTcs.TrySetResult(new ArgumentNullException(nameof(control)));
            throw exceptionTcs.Task.Result;
        }

        Thread thread = new Thread(() =>
        {
            try
            {
                control.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                control.Arrange(new SWRect(control.DesiredSize));

                var stopwatch = System.Diagnostics.Stopwatch.StartNew();
                Thread.Sleep(startupDelayMs);

                List<WpfControlRect> wpfRects = WpfWalker.Walk(control);
                var controls = ConvertToControlRects(wpfRects);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                var registry = new RuleRegistry();
                configureRules(registry);
                var context = new RuleContext(controls, GetFormSize(control), DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
                var issues = registry.Execute(context);

                resultTcs.SetResult(new LayoutReport(issues, controls));
            }
            catch (Exception ex)
            {
                exceptionTcs.TrySetResult(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();

        var completed = await WaitForAny(resultTcs.Task, exceptionTcs.Task, timeoutSeconds).ConfigureAwait(false);
        if (completed == exceptionTcs.Task)
            throw await exceptionTcs.Task.ConfigureAwait(false);
        return resultTcs.Task.Result!;
    }

    private static IReadOnlyList<ControlRect> ConvertToControlRects(List<WpfControlRect> wpfRects)
    {
        var results = new List<ControlRect>();
        foreach (var wpf in wpfRects)
        {
            var rect = new System.Drawing.Rectangle(
                (int)wpf.Bounds.X,
                (int)wpf.Bounds.Y,
                (int)wpf.Bounds.Width,
                (int)wpf.Bounds.Height);
            var size = new System.Drawing.Size((int)wpf.Width, (int)wpf.Height);
            var location = new System.Drawing.Point((int)wpf.Bounds.X, (int)wpf.Bounds.Y);

            results.Add(new ControlRect(
                wpf.Name,
                wpf.Type,
                rect,
                location,
                size,
                System.Windows.Forms.DockStyle.None,
                System.Windows.Forms.AnchorStyles.None,
                false,
                new System.Windows.Forms.Padding((int)wpf.Margin.Left, (int)wpf.Margin.Top, (int)wpf.Margin.Right, (int)wpf.Margin.Bottom),
                (int)wpf.Margin.Left,
                (int)wpf.Margin.Top,
                (int)wpf.Margin.Right,
                (int)wpf.Margin.Bottom,
                wpf.Visibility,
                wpf.IsEnabled,
                wpf.ParentName,
                wpf.ParentType,
                wpf.Depth,
                text: wpf.AccessibleName,
                fontSize: (float)wpf.FontSize,
                accessibleName: wpf.AccessibleName,
                accessibleDescription: wpf.ToolTip,
                tabStop: wpf.IsEnabled));
        }
        return results;
    }

    private static System.Drawing.Size GetFormSize(Window window)
    {
        return new System.Drawing.Size((int)window.ActualWidth, (int)window.ActualHeight);
    }

    private static System.Drawing.Size GetFormSize(ContentControl control)
    {
        return new System.Drawing.Size((int)control.ActualWidth, (int)control.ActualHeight);
    }

    private static RuleRegistry CreateDefaultRegistry()
    {
        return new RuleRegistry()
            .Register<NoOverlapsRule>()
            .Register<NoClippingRule>()
            .Register<NoGapsRule>()
            .Register<ScrollAccessibleRule>()
            .Register<DockHierarchyRule>()
            .Register<AutoSizeCorrectRule>()
            .Register<MinimumSizeRule>()
            .Register<TlpOverflowRule>()
            .Register<TlpAutoSizeConflictRule>()
            .Register<TlpDockConflictRule>()
            .Register<TabOrderAlignmentRule>()
            .Register<EmptyAccessibleNameRule>()
            .Register<SmallInteractiveTargetRule>()
            .Register<MissingLabelRule>()
            .Register<FontTooSmallRule>()
            .Register<ColorOnlyInfoRule>()
            .Register<MissingFormLabelRule>()
            .Register<TabStopOnDisabledRule>()
            .Register<ZoomDistortionRule>()
            .Register<ControlCountLimitRule>()
            .Register<RenderTimeLimitRule>()
            .Register<DeepNestingRule>()
            .Register<LargeControlCountRule>()
            .Register<HiddenControlWasteRule>();
    }

    private static async Task<Task> WaitForAny(Task t1, Task t2, int timeoutSeconds)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        return await Task.WhenAny(t1, t2, Task.Delay(int.MaxValue, cts.Token)).ConfigureAwait(false);
    }
}
