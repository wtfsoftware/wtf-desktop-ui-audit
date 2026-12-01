using Avalonia;
using Avalonia.Controls;
using AvaloniaRect = global::Avalonia.Rect;
using Wtf.DesktopUiAudit.Headless.AvaloniaRules;
using Wtf.DesktopUiAudit.Headless.Rules;
using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit;

/// <summary>
/// Public API for headless Avalonia layout checking.
/// Walks the visual tree of a caller-owned Window/Control and runs layout
/// accessibility rules via the shared RuleEngine. Checks execute on the calling
/// thread: since Avalonia 12 every AvaloniaObject is bound to the Dispatcher of
/// the thread that created it, so a worker thread cannot access it. The
/// timeoutSeconds parameters are kept for API compatibility and are unused.
/// </summary>
public static class AvaloniaInspector
{
    private const int DefaultStartupDelayMs = 200;
    private const int DefaultTimeoutSeconds = 30;
    private const float DefaultDpiX = 96f;
    private const float DefaultDpiY = 96f;

    /// <summary>
    /// Check an Avalonia Window using default settings.
    /// </summary>
    public static LayoutReport CheckWindow(Window window, int? startupDelayMs = null, int? timeoutSeconds = null)
    {
        return CheckWindowAsync(window, startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check an Avalonia Control using default settings.
    /// </summary>
    public static LayoutReport CheckControl(Control control, int? startupDelayMs = null, int? timeoutSeconds = null)
    {
        return CheckControlAsync(control, startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check an Avalonia Window async using default settings.
    /// </summary>
    public static Task<LayoutReport> CheckWindowAsync(Window window, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        if (window is null)
            throw new ArgumentNullException(nameof(window));

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        Thread.Sleep(startupDelayMs);

        List<AvaloniaControlRect> avaloniaRects = AvaloniaWalker.Walk(window);
        var controls = ConvertToControlRects(avaloniaRects);
        var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

        var registry = CreateDefaultRegistry();
        var context = new RuleContext(WithoutChrome(controls), GetFormSize(window), DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
        var issues = registry.Execute(context);

        return Task.FromResult(new LayoutReport(issues, controls));
    }

    /// <summary>
    /// Check an Avalonia control async using default settings.
    /// </summary>
    public static Task<LayoutReport> CheckControlAsync(Control control, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        if (control is null)
            throw new ArgumentNullException(nameof(control));

        control.Measure(new Avalonia.Size(double.PositiveInfinity, double.PositiveInfinity));
        control.Arrange(new AvaloniaRect(control.DesiredSize));

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        Thread.Sleep(startupDelayMs);

        List<AvaloniaControlRect> avaloniaRects = AvaloniaWalker.Walk(control);
        var controls = ConvertToControlRects(avaloniaRects);
        var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

        var registry = CreateDefaultRegistry();
        var context = new RuleContext(WithoutChrome(controls), GetFormSize(control), DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
        var issues = registry.Execute(context);

        return Task.FromResult(new LayoutReport(issues, controls));
    }

    /// <summary>
    /// Check an Avalonia control using custom rules.
    /// </summary>
    public static LayoutReport CheckWithRules(Control control, Action<RuleRegistry> configureRules, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        return CheckWithRulesAsync(control, configureRules, startupDelayMs, timeoutSeconds).GetAwaiter().GetResult();
    }

    public static Task<LayoutReport> CheckWithRulesAsync(Control control, Action<RuleRegistry> configureRules, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        if (control is null)
            throw new ArgumentNullException(nameof(control));

        control.Measure(new Avalonia.Size(double.PositiveInfinity, double.PositiveInfinity));
        control.Arrange(new AvaloniaRect(control.DesiredSize));

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        Thread.Sleep(startupDelayMs);

        List<AvaloniaControlRect> avaloniaRects = AvaloniaWalker.Walk(control);
        var controls = ConvertToControlRects(avaloniaRects);
        var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

        var registry = new RuleRegistry();
        configureRules(registry);
        var context = new RuleContext(WithoutChrome(controls), GetFormSize(control), DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
        var issues = registry.Execute(context);

        return Task.FromResult(new LayoutReport(issues, controls));
    }

    // Rules judge the app, not third-party template internals: chrome is dropped from
    // rule input and kept in report.Controls for inspection (mirrors WpfInspector).
    private static IReadOnlyList<ControlRect> WithoutChrome(IReadOnlyList<ControlRect> controls)
        => controls.Where(c => !c.IsTemplateChrome).ToList();

    private static IReadOnlyList<ControlRect> ConvertToControlRects(List<AvaloniaControlRect> avaloniaRects)
    {
        var results = new List<ControlRect>();
        foreach (var avalonia in avaloniaRects)
        {
            var rect = new System.Drawing.Rectangle(
                (int)avalonia.Bounds.X,
                (int)avalonia.Bounds.Y,
                (int)avalonia.Bounds.Width,
                (int)avalonia.Bounds.Height);
            var size = new System.Drawing.Size((int)avalonia.Width, (int)avalonia.Height);
            var location = new System.Drawing.Point((int)avalonia.Bounds.X, (int)avalonia.Bounds.Y);
            var absolute = new System.Drawing.Rectangle(
                (int)avalonia.AbsoluteBounds.X,
                (int)avalonia.AbsoluteBounds.Y,
                (int)avalonia.AbsoluteBounds.Width,
                (int)avalonia.AbsoluteBounds.Height);

            results.Add(new ControlRect(
                avalonia.Name,
                avalonia.Type,
                rect,
                location,
                size,
                System.Windows.Forms.DockStyle.None,
                System.Windows.Forms.AnchorStyles.None,
                false,
                new System.Windows.Forms.Padding((int)avalonia.Margin.Left, (int)avalonia.Margin.Top, (int)avalonia.Margin.Right, (int)avalonia.Margin.Bottom),
                (int)avalonia.Margin.Left,
                (int)avalonia.Margin.Top,
                (int)avalonia.Margin.Right,
                (int)avalonia.Margin.Bottom,
                avalonia.IsVisible,
                avalonia.IsEnabled,
                avalonia.ParentName,
                avalonia.ParentType,
                avalonia.Depth,
                text: avalonia.AccessibleName,
                fontSize: (float)avalonia.FontSize,
                accessibleName: avalonia.AccessibleName,
                accessibleDescription: avalonia.ToolTip,
                tabStop: avalonia.IsEnabled,
                absoluteBounds: absolute,
                isTemplateChrome: avalonia.IsTemplateChrome));
        }
        return results;
    }

    private static System.Drawing.Size GetFormSize(Window window)
    {
        return new System.Drawing.Size((int)window.Bounds.Width, (int)window.Bounds.Height);
    }

    private static System.Drawing.Size GetFormSize(Control control)
    {
        return new System.Drawing.Size((int)control.Bounds.Width, (int)control.Bounds.Height);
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
}
