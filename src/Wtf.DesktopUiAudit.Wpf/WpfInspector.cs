using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Threading;
using SWRect = System.Windows.Rect;
using Wtf.DesktopUiAudit.Headless.Rules;
using Wtf.DesktopUiAudit.Rules;
using WpfRules = Wtf.DesktopUiAudit.Headless.WpfRules;

namespace Wtf.DesktopUiAudit;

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
    /// WPF thread affinity: the check runs on the thread that owns the window
    /// (inline when called from it); if the owning thread does not run it within
    /// timeoutSeconds, a TimeoutException is thrown.
    /// </summary>
    public static LayoutReport CheckWindow(Window window, int? startupDelayMs = null, int? timeoutSeconds = null, bool expandTabs = true)
    {
        if (window is null)
            throw new ArgumentNullException(nameof(window));
        return SyncDispatch(window.Dispatcher, () => RunWindowCheck(window, startupDelayMs ?? DefaultStartupDelayMs, null, expandTabs), timeoutSeconds ?? DefaultTimeoutSeconds);
    }

    /// <summary>
    /// Check a WPF UserControl using default settings.
    /// WPF thread affinity: the check runs on the thread that owns the control
    /// (inline when called from it); if the owning thread does not run it within
    /// timeoutSeconds, a TimeoutException is thrown.
    /// </summary>
    public static LayoutReport CheckUserControl(ContentControl control, int? startupDelayMs = null, int? timeoutSeconds = null, bool expandTabs = true)
    {
        if (control is null)
            throw new ArgumentNullException(nameof(control));
        return SyncDispatch(control.Dispatcher, () => RunContentCheck(control, startupDelayMs ?? DefaultStartupDelayMs, null, expandTabs), timeoutSeconds ?? DefaultTimeoutSeconds);
    }

    /// <summary>
    /// Check a WPF Window async. The check runs on the window's dispatcher thread;
    /// if that thread does not pump within timeoutSeconds, a TimeoutException is thrown.
    /// </summary>
    public static async Task<LayoutReport> CheckWindowAsync(Window window, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds, bool expandTabs = true)
    {
        if (window is null)
            throw new ArgumentNullException(nameof(window));
        return await DispatchedCheck(window, () => RunWindowCheck(window, startupDelayMs, null, expandTabs), timeoutSeconds).ConfigureAwait(false);
    }

    /// <summary>
    /// Check a WPF UserControl async. The check runs on the control's dispatcher thread;
    /// if that thread does not pump within timeoutSeconds, a TimeoutException is thrown.
    /// </summary>
    public static async Task<LayoutReport> CheckUserControlAsync(ContentControl control, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds, bool expandTabs = true)
    {
        if (control is null)
            throw new ArgumentNullException(nameof(control));
        return await DispatchedCheck(control, () => RunContentCheck(control, startupDelayMs, null, expandTabs), timeoutSeconds).ConfigureAwait(false);
    }

    /// <summary>
    /// Check a WPF control using custom rules; if the owning thread does not run the
    /// check within timeoutSeconds, a TimeoutException is thrown.
    /// </summary>
    public static LayoutReport CheckWithRules(ContentControl control, Action<RuleRegistry> configureRules, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds, bool expandTabs = true)
    {
        if (control is null)
            throw new ArgumentNullException(nameof(control));
        return SyncDispatch(control.Dispatcher, () => RunContentCheck(control, startupDelayMs, configureRules, expandTabs), timeoutSeconds);
    }

    /// <summary>
    /// Check a WPF control using custom rules, async.
    /// </summary>
    public static async Task<LayoutReport> CheckWithRulesAsync(ContentControl control, Action<RuleRegistry> configureRules, int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds, bool expandTabs = true)
    {
        if (control is null)
            throw new ArgumentNullException(nameof(control));
        return await DispatchedCheck(control, () => RunContentCheck(control, startupDelayMs, configureRules, expandTabs), timeoutSeconds).ConfigureAwait(false);
    }

    // WPF objects must be accessed on their owning thread — never walk from a fresh one.
    // Same thread runs inline; foreign thread waits on the dispatcher up to timeoutSeconds.
    private static LayoutReport SyncDispatch(Dispatcher dispatcher, Func<LayoutReport> check, int timeoutSeconds)
    {
        if (dispatcher.CheckAccess())
            return check();
        var op = dispatcher.InvokeAsync(check);
        if (op.Wait(TimeSpan.FromSeconds(timeoutSeconds)) != DispatcherOperationStatus.Completed)
            throw new TimeoutException($"WPF layout check exceeded {timeoutSeconds}s — the owning thread is not pumping its dispatcher.");
        return op.Result;
    }

    private static async Task<LayoutReport> DispatchedCheck(DispatcherObject target, Func<LayoutReport> check, int timeoutSeconds)
    {
        var op = target.Dispatcher.InvokeAsync(check);
        var completed = await Task.WhenAny(op.Task, Task.Delay(TimeSpan.FromSeconds(timeoutSeconds))).ConfigureAwait(false);
        if (completed != op.Task)
            throw new TimeoutException($"WPF layout check exceeded {timeoutSeconds}s — the owning thread is not pumping its dispatcher.");
        return await op.Task.ConfigureAwait(false);
    }

    /// <summary>
    /// Parses XAML bound to code-behind (`x:Class`, event-handler methods) that a
    /// standalone parse cannot resolve: strips the class directive, then removes the
    /// offending handler attributes one per failed parse as the parser reports them.
    /// <paramref name="baseUri"/> (the source file) lets relative resources like merged
    /// dictionaries resolve. Non-handler parse errors propagate unchanged.
    /// </summary>
    public static object ParseXaml(string xaml, Uri? baseUri = null)
    {
        if (xaml is null)
            throw new ArgumentNullException(nameof(xaml));

        ParserContext? context = baseUri is null ? null : new ParserContext { BaseUri = baseUri };
        try
        {
            return XamlReader.Parse(xaml, context);
        }
        catch (XamlParseException)
        {
            // retry below without the code-behind couplings
        }

        xaml = ClassDirectiveRegex.Replace(xaml, string.Empty, 1);
        var thread = Thread.CurrentThread;
        var culture = thread.CurrentCulture;
        var uiCulture = thread.CurrentUICulture;
        // Invariant culture so the parse errors have stable English wording to match.
        thread.CurrentCulture = thread.CurrentUICulture = CultureInfo.InvariantCulture;
        try
        {
            while (true)
            {
                try
                {
                    return XamlReader.Parse(xaml, context);
                }
                catch (XamlParseException ex)
                {
                    var m = HandlerTextRegex.Match(ex.Message);
                    if (!m.Success)
                        throw;
                    // Drop only the first attribute carrying the reported name: if a property
                    // merely shares the value (Content="Go" vs Click="Go"), the next parse
                    // still reports the handler and that attribute goes too.
                    var next = AttributeWithValueRegex(m.Groups[1].Value).Replace(xaml, string.Empty, 1);
                    if (next == xaml)
                        throw;
                    xaml = next;
                }
            }
        }
        finally
        {
            thread.CurrentCulture = culture;
            thread.CurrentUICulture = uiCulture;
        }
    }

    private static readonly Regex ClassDirectiveRegex =
        new(@"\s*x:Class\s*=\s*(?:""[^""]*""|'[^']*')", RegexOptions.Compiled);
    private static readonly Regex HandlerTextRegex =
        new(@"from the text '([^']+)'", RegexOptions.Compiled);

    private static Regex AttributeWithValueRegex(string value)
    {
        string v = Regex.Escape(value);
        return new Regex(@"\s+[A-Za-z_][A-Za-z0-9_.:.]*\s*=\s*(?:""" + v + @"""|'" + v + @"')", RegexOptions.Compiled);
    }

    private static LayoutReport RunWindowCheck(Window window, int startupDelayMs, Action<RuleRegistry>? configureRules, bool expandTabs)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        if (startupDelayMs > 0)
            Thread.Sleep(startupDelayMs);

        // An unshown Window never lays out its template; walk its content element directly.
        UIElement root = window.Content as UIElement ?? window;
        var formSize = GetWindowSize(window);
        // Measure at the window size: an unbounded pass lets wrapped text report past the
        // window edge and boundary rules compare that inflated width against the window.
        List<WpfControlRect> wpfRects = WpfWalker.Walk(root, expandTabs, new Size(formSize.Width, formSize.Height));
        var controls = ConvertToControlRects(wpfRects);
        var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

        var registry = CreateRegistry(configureRules);
        // Rules judge the app, not third-party template internals: chrome is dropped from
        // rule input (naming/size/contrast findings on toggle tracks are noise) and kept
        // in report.Controls for inspection.
        var context = new RuleContext(WithoutChrome(controls), formSize, DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
        return new LayoutReport(registry.Execute(context), controls);
    }

    private static LayoutReport RunContentCheck(ContentControl control, int startupDelayMs, Action<RuleRegistry>? configureRules, bool expandTabs)
    {
        control.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        control.Arrange(new SWRect(control.DesiredSize));

        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        if (startupDelayMs > 0)
            Thread.Sleep(startupDelayMs);

        List<WpfControlRect> wpfRects = WpfWalker.Walk(control, expandTabs);
        var controls = ConvertToControlRects(wpfRects);
        var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

        var registry = CreateRegistry(configureRules);
        var context = new RuleContext(WithoutChrome(controls), GetFormSize(control), DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
        return new LayoutReport(registry.Execute(context), controls);
    }

    // See RunWindowCheck: template chrome never feeds rules. Non-chrome controls can never
    // have a chrome parent (the flag propagates to every recorded descendant), so dropping
    // chrome keeps every remaining control's ParentName resolvable inside the rule input.
    private static IReadOnlyList<ControlRect> WithoutChrome(IReadOnlyList<ControlRect> controls)
        => controls.Where(c => !c.IsTemplateChrome).ToList();

    private static RuleRegistry CreateRegistry(Action<RuleRegistry>? configureRules)
    {
        if (configureRules is not null)
        {
            var custom = new RuleRegistry();
            configureRules(custom);
            return custom;
        }
        return CreateDefaultRegistry();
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
                tabStop: wpf.IsEnabled,
                // WPF bounds are already root-absolute; keep AbsoluteBounds in that same
                // space so edge comparisons (L002) never mix coordinate systems.
                absoluteBounds: rect,
                isTemplateChrome: wpf.IsTemplateChrome));
        }
        return results;
    }

    // ActualWidth is 0 until the window is shown; fall back to the declared size.
    private static System.Drawing.Size GetWindowSize(Window window)
    {
        var w = window.ActualWidth > 0 ? window.ActualWidth
            : double.IsNaN(window.Width) ? 800.0 : window.Width;
        var h = window.ActualHeight > 0 ? window.ActualHeight
            : double.IsNaN(window.Height) ? 600.0 : window.Height;
        return new System.Drawing.Size((int)w, (int)h);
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
            .Register<HiddenControlWasteRule>()
            .Register<WpfRules.AlignmentConflictRule>()
            .Register<WpfRules.MarginOverflowRule>()
            .Register<WpfRules.CanvasDetachmentRule>()
            .Register<WpfRules.ControlOverlapRule>()
            .Register<WpfRules.MissingAutomationNameRule>();
    }
}
