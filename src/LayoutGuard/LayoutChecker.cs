using System.Diagnostics;
using System.Windows.Forms;
using LayoutGuard.Headless.Rules;
using LayoutGuard.Rules;
using LayoutGuard.VisualAnalysis;

namespace LayoutGuard;

/// <summary>
/// Public API for headless layout checking.
/// Creates a form in an STA thread, lets WinForms layout engines run, then walks the control tree
/// and runs all rules via the RuleEngine.
/// </summary>
///
/// ## Architecture
///
/// ```
/// LayoutChecker.Check<T>()
///   L- STA thread > CreateControl() > startupDelay > Application.DoEvents()
///   L- ControlWalker.Walk(form) > ControlRect[]
///   L- RuleRegistry.ApplyProfile() > enabled rules
///   L- RuleRegistry.Execute(context) > Issue[]
///   L- LayoutReport(Issues, Controls)
/// ```
public static class LayoutChecker
{
    /// <summary>Walk the tree, realizing every TabControl page in turn: content of
    /// unselected pages gets no realized layout until shown, so a single pass misses it.
    /// Pages are selected one by one, walked, then the original selection is restored.</summary>
    private static List<ControlRect> WalkWithTabs(Form form)
    {
        var scope = new ControlWalker.NameScope();
        var results = new List<ControlRect>();
        ControlWalker.WalkInto(form, scope, results);
        RealizeTabPages(form, results, scope);
        return results;
    }

    private static void RealizeTabPages(Control parent, List<ControlRect> results, ControlWalker.NameScope scope)
    {
        foreach (Control c in parent.Controls)
        {
            if (c is TabControl tc)
            {
                var initial = tc.SelectedTab;
                var originalIndex = tc.SelectedIndex;
                foreach (TabPage page in tc.TabPages)
                {
                    // The initial page is already in the main walk — re-walking it would
                    // duplicate its controls (and a rule would see phantom self-overlaps).
                    if (page != initial)
                    {
                        tc.SelectedTab = page;
                        Thread.Sleep(30);
                        Application.DoEvents();
                        ControlWalker.WalkInto(page, scope, results);
                    }
                    // Nested tabs lay out only while their outer page is shown.
                    RealizeTabPages(page, results, scope);
                }
                if (originalIndex >= 0 && tc.SelectedIndex != originalIndex)
                {
                    tc.SelectedIndex = originalIndex;
                    Application.DoEvents(); // let the restore paint before callers screenshot
                }
            }
            else
            {
                RealizeTabPages(c, results, scope);
            }
        }
    }

    private const int DefaultTimeoutSeconds = 30;
    private const int DefaultStartupDelayMs = 200;
    private const float DefaultDpiX = 96f;
    private const float DefaultDpiY = 96f;

    /// <summary>
    /// Check a form type using default settings.
    /// </summary>
    public static LayoutReport Check<T>(int? startupDelayMs = null,
        int? timeoutSeconds = null) where T : Form, new()
    {
        return CheckAsync<T>(startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a form with visual analysis enabled.
    /// Captures screenshot and runs heuristic + vision analysis.
    /// </summary>
    public static LayoutReport CheckWithVisual<T>(VisualAnalysisConfig? visualConfig = null,
        int? startupDelayMs = null, int? timeoutSeconds = null) where T : Form, new()
    {
        return CheckWithVisualAsync<T>(visualConfig, startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a form instance with visual analysis enabled.
    /// </summary>
    public static LayoutReport CheckWithVisual(Form form, VisualAnalysisConfig? visualConfig = null,
        int? startupDelayMs = null, int? timeoutSeconds = null)
    {
        return CheckWithVisualAsync(form, visualConfig, startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a form instance using default settings.
    /// </summary>
    public static LayoutReport Check(Form form, int? startupDelayMs = null,
        int? timeoutSeconds = null, RenderOptions? options = null)
    {
        return CheckAsync(form, startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds, options).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a form instance using default settings (async).
    /// If the form already has its handle created (Visible=true on calling thread),
    /// a fresh instance is created on the STA thread to ensure correct layout.
    /// </summary>
    public static async Task<LayoutReport> CheckAsync(Form form, int startupDelayMs = DefaultStartupDelayMs,
        int timeoutSeconds = DefaultTimeoutSeconds, RenderOptions? options = null)
    {
        var resultTcs = new TaskCompletionSource<LayoutReport>();
        var exceptionTcs = new TaskCompletionSource<Exception>();

        Thread thread = new Thread(() =>
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                Form activeForm;
                if (form.IsHandleCreated)
                {
                    activeForm = (Form)Activator.CreateInstance(form.GetType())!;
                    activeForm.Visible = true;
                }
                else
                {
                    activeForm = form;
                    activeForm.Visible = true;
                }

                // Mutations must hit the instance that actually lays out — including
                // the one re-created above — before CreateControl settles the layout.
                options?.ApplyTo(activeForm);

                activeForm.CreateControl();
                activeForm.PerformLayout();

                var stopwatch = Stopwatch.StartNew();
                Thread.Sleep(startupDelayMs);
                Application.DoEvents();

                var controls = WalkWithTabs(activeForm);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                var registry = CreateDefaultRegistry();
                var context = new RuleContext(controls, activeForm.Size, DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
                var issues = registry.Execute(context).ToList();

                if (options?.ContextLabel is { } label)
                    foreach (var issue in issues)
                        issue.RuleId = $"{issue.RuleId}@{label}";

                // Dispose on this thread BEFORE completing the await (see CheckWithVisualAsync).
                try { if (!activeForm.IsDisposed) activeForm.Dispose(); } catch { }
                resultTcs.SetResult(new LayoutReport(issues, controls));
            }
            catch (Exception ex)
            {
                exceptionTcs.TrySetResult(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Name = $"LayoutChecker-{form.GetType().Name}";
        thread.Start();

        var completed = await WaitForAny(resultTcs.Task, exceptionTcs.Task, timeoutSeconds).ConfigureAwait(false);
        if (completed == exceptionTcs.Task) throw await exceptionTcs.Task.ConfigureAwait(false);
        return resultTcs.Task.Result!;
    }

    /// <summary>
    /// Check a form type using default settings (async).
    /// </summary>
    public static async Task<LayoutReport> CheckAsync<T>(int startupDelayMs = DefaultStartupDelayMs,
        int timeoutSeconds = DefaultTimeoutSeconds) where T : Form, new()
    {
        var resultTcs = new TaskCompletionSource<LayoutReport>();
        var exceptionTcs = new TaskCompletionSource<Exception>();

        Thread thread = new Thread(() =>
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using var form = (Form)Activator.CreateInstance(typeof(T))!;
                form.Visible = true;
                form.CreateControl();
                form.PerformLayout();

                var stopwatch = Stopwatch.StartNew();
                Thread.Sleep(startupDelayMs);
                Application.DoEvents();

                var controls = WalkWithTabs(form);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                var registry = CreateDefaultRegistry();
                var context = new RuleContext(controls, form.Size, DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
                var issues = registry.Execute(context);

                // Dispose on this thread BEFORE completing the await, or the awaiting
                // thread's Dispose races with ours and corrupts Control.PropertyStore.
                try { if (!form.IsDisposed) form.Dispose(); } catch { }
                resultTcs.SetResult(new LayoutReport(issues, controls));
            }
            catch (Exception ex)
            {
                exceptionTcs.TrySetResult(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Name = $"LayoutChecker-{typeof(T).Name}";
        thread.Start();

        var completed = await WaitForAny(resultTcs.Task, exceptionTcs.Task, timeoutSeconds).ConfigureAwait(false);
        if (completed == exceptionTcs.Task) throw await exceptionTcs.Task.ConfigureAwait(false);
        return resultTcs.Task.Result!;
    }

    /// <summary>
    /// Check a form using custom rules.
    /// </summary>
    public static LayoutReport CheckWithRules(Form form, Action<RuleRegistry> configureRules, int startupDelayMs = DefaultStartupDelayMs,
        int timeoutSeconds = DefaultTimeoutSeconds)
    {
        return CheckWithRulesAsync(form, configureRules, startupDelayMs, timeoutSeconds).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a form type using custom rules.
    /// </summary>
    public static LayoutReport CheckWithRules<T>(Action<RuleRegistry> configureRules, int startupDelayMs = DefaultStartupDelayMs,
        int timeoutSeconds = DefaultTimeoutSeconds) where T : Form, new()
    {
        return CheckWithRulesAsync<T>(configureRules, startupDelayMs, timeoutSeconds).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a form instance with custom rules (async).
    /// </summary>
    public static async Task<LayoutReport> CheckWithRulesAsync(Form form, Action<RuleRegistry> configureRules,
        int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        var resultTcs = new TaskCompletionSource<LayoutReport>();
        var exceptionTcs = new TaskCompletionSource<Exception>();

        Thread thread = new Thread(() =>
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                form.CreateControl();
                form.PerformLayout();

                var stopwatch = Stopwatch.StartNew();
                Thread.Sleep(startupDelayMs);
                Application.DoEvents();

                var controls = WalkWithTabs(form);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                var registry = new RuleRegistry();
                configureRules(registry);
                var context = new RuleContext(controls, form.Size, DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
                var issues = registry.Execute(context);

                // Dispose on this thread BEFORE completing the await, or the awaiting
                // thread's Dispose races with ours and corrupts Control.PropertyStore.
                try { if (!form.IsDisposed) form.Dispose(); } catch { }
                resultTcs.SetResult(new LayoutReport(issues, controls));
            }
            catch (Exception ex)
            {
                exceptionTcs.TrySetResult(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Name = $"LayoutChecker-{form.GetType().Name}";
        thread.Start();

        var completed = await WaitForAny(resultTcs.Task, exceptionTcs.Task, timeoutSeconds).ConfigureAwait(false);
        if (completed == exceptionTcs.Task) throw await exceptionTcs.Task.ConfigureAwait(false);
        return resultTcs.Task.Result!;
    }

    /// <summary>
    /// Check a form type with custom rules (async).
    /// </summary>
    public static async Task<LayoutReport> CheckWithRulesAsync<T>(Action<RuleRegistry> configureRules,
        int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds) where T : Form, new()
    {
        var resultTcs = new TaskCompletionSource<LayoutReport>();
        var exceptionTcs = new TaskCompletionSource<Exception>();

        Thread thread = new Thread(() =>
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using var form = (Form)Activator.CreateInstance(typeof(T))!;
                form.Visible = true;
                form.CreateControl();
                form.PerformLayout();

                var stopwatch = Stopwatch.StartNew();
                Thread.Sleep(startupDelayMs);
                Application.DoEvents();

                var controls = WalkWithTabs(form);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                var registry = new RuleRegistry();
                configureRules(registry);
                var context = new RuleContext(controls, form.Size, DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
                var issues = registry.Execute(context);

                // Dispose on this thread BEFORE completing the await, or the awaiting
                // thread's Dispose races with ours and corrupts Control.PropertyStore.
                try { if (!form.IsDisposed) form.Dispose(); } catch { }
                resultTcs.SetResult(new LayoutReport(issues, controls));
            }
            catch (Exception ex)
            {
                exceptionTcs.TrySetResult(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Name = $"LayoutChecker-{typeof(T).Name}";
        thread.Start();

        var completed = await WaitForAny(resultTcs.Task, exceptionTcs.Task, timeoutSeconds).ConfigureAwait(false);
        if (completed == exceptionTcs.Task) throw await exceptionTcs.Task.ConfigureAwait(false);
        return resultTcs.Task.Result!;
    }

    /// <summary>
    /// Create the default rule registry with all built-in rules registered.
    /// </summary>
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
            // Accessibility rules
            .Register<TabOrderAlignmentRule>()
            .Register<EmptyAccessibleNameRule>()
            .Register<LowContrastColorRule>()
            .Register<SmallInteractiveTargetRule>()
            .Register<MissingLabelRule>()
            .Register<FontTooSmallRule>()
            .Register<ColorOnlyInfoRule>()
            .Register<MissingFormLabelRule>()
            .Register<TabStopOnDisabledRule>()
            .Register<ZoomDistortionRule>()
            // Performance rules
            .Register<ControlCountLimitRule>()
            .Register<RenderTimeLimitRule>()
            .Register<DeepNestingRule>()
            .Register<LargeControlCountRule>()
            .Register<HiddenControlWasteRule>();
    }

    /// <summary>
    /// Create a rule registry configured from a .layoutguard.json config file.
    /// </summary>
    public static RuleRegistry CreateConfiguredRegistry(string configPath)
    {
        var config = LintConfig.Load(configPath);
        var registry = CreateDefaultRegistry();

        // Apply profile if specified
        if (config.Profiles?.ContainsKey("default") == true)
        {
            var profile = config.Profiles["default"];
            if (!string.IsNullOrEmpty(profile.SeverityOverride))
            {
                var severity = ParseSeverity(profile.SeverityOverride);
                foreach (var rule in registry.All)
                {
                    rule.OverrideSeverity = severity;
                }
            }

            if (profile.IncludeRules?.Any() == true || profile.ExcludeRules?.Any() == true)
            {
                registry.ApplyFilter(
                    includePattern: profile.IncludeRules?.Any() == true ? string.Join(",", profile.IncludeRules) : null,
                    excludePattern: profile.ExcludeRules?.Any() == true ? string.Join(",", profile.ExcludeRules) : null);
            }
        }

        // Apply per-rule severity overrides
        if (config.RuleSeverities != null)
        {
            foreach (var (ruleId, severityStr) in config.RuleSeverities)
            {
                if (Enum.TryParse(severityStr, true, out Severity severity))
                {
                    registry.SetSeverity(ruleId, severity);
                }
            }
        }

        return registry;
    }

    private static Severity ParseSeverity(string s)
    {
        return s.ToLowerInvariant() switch
        {
            "error" => Severity.Error,
            "warning" => Severity.Warning,
            "info" => Severity.Info,
            _ => Severity.Warning
        };
    }

    /// <summary>
    /// Check a form type with visual analysis (async).
    /// Captures screenshot and runs heuristic + vision visual analysis.
    /// </summary>
    public static async Task<LayoutReport> CheckWithVisualAsync<T>(VisualAnalysisConfig? visualConfig = null,
        int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds) where T : Form, new()
    {
        timeoutSeconds = ScaleTimeoutForVisual(visualConfig, timeoutSeconds);
        var resultTcs = new TaskCompletionSource<LayoutReport>();
        var exceptionTcs = new TaskCompletionSource<Exception>();

        Thread thread = new Thread(() =>
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                using var form = (Form)Activator.CreateInstance(typeof(T))!;
                form.Visible = true;
                form.CreateControl();
                form.PerformLayout();

                var stopwatch = Stopwatch.StartNew();
                Thread.Sleep(startupDelayMs);
                Application.DoEvents();

                var controls = WalkWithTabs(form);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                // Capture screenshot
                byte[]? screenshotBytes = null;
                VisualAnalysisResult? visualResult = null;

                if (visualConfig?.Enabled == true)
                {
                    screenshotBytes = ScreenshotCapture.CaptureForm(form);
                    visualResult = HeuristicAnalyzer.Analyze(
                        screenshotBytes, controls, form.Size, DefaultDpiX, DefaultDpiY, visualConfig);

                    // Run vision model if enabled
                    if (visualConfig.Layer == "vision" || visualConfig.Layer == "both")
                    {
                        var visionConfig = visualConfig.Vision;
                        if (visionConfig != null && screenshotBytes != null)
                        {
                            IVisionBackend? backend = null;
                            try
                            {
                                backend = VisionBackendFactory.Create(visionConfig);
                                if (backend.IsReady)
                                {
                                    var img = ScreenshotImage.FromBytes(screenshotBytes);
                                    var vCtx = new VisualContext(img, controls, form.Size, DefaultDpiX, DefaultDpiY, screenshotBytes, visualConfig);
                                    // Run vision analysis with new AnalyzeAsync API
                                    foreach (var question in visionConfig.Questions)
                                    {
                                        try
                                        {
                                            var opt = new VisionAnalyzeOptions { Question = question };
                                            var result = backend.AnalyzeAsync(screenshotBytes, opt, CancellationToken.None).GetAwaiter().GetResult();
                                            if (!string.IsNullOrEmpty(result.Answer))
                                            {
                                                var parsed = VisionAnswerParser.ParseAnswer(result.Answer!, question, vCtx);
                                                foreach (var vi in parsed)
                                                {
                                                    visualResult.Add(vi);
                                                }
                                            }
                                        }
                                        catch (Exception ex)
                                        {
                                            Console.Error.WriteLine($"  [Vision] Question failed: {ex.Message}");
                                        }
                                    }
                                    img.Dispose();
                                }
                                else
                                {
                                    Console.Error.WriteLine($"  [Vision] Backend '{visionConfig.Backend}' reported not ready.");
                                }
                            }
                            catch (VisionBackendException ex)
                            {
                                Console.Error.WriteLine($"  [Vision] Backend error: {ex.Message}");
                            }
                            finally
                            {
                                backend?.Dispose();
                            }
                        }
                    }
                }

                var registry = CreateDefaultRegistry();

                // Store screenshot in context extensions for IRule access
                var ctxExtensions = new Dictionary<string, object?>
                {
                    { "screenshot", screenshotBytes },
                    { "visualResult", visualResult },
                    { "visualConfig", visualConfig }
                };

                var context = new RuleContext(controls, form.Size, DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
                foreach (var (key, value) in ctxExtensions)
                {
                    context.SetExtension(key, value);
                }

                var issues = new List<LayoutIssue>(registry.Execute(context));

                // Add visual issues to the main issue list
                if (visualResult != null && visualResult.HasIssues)
                {
                    foreach (var vi in visualResult.Issues)
                    {
                        var layoutIssue = vi.Region.HasValue
                            ? LayoutIssue.CreateWithRegion(
                                ruleId: vi.RuleId,
                                ruleName: vi.RuleName,
                                severity: vi.Severity,
                                region: vi.Region.Value,
                                controlName: vi.ControlName,
                                controlType: vi.ControlType,
                                detail: vi.Detail,
                                fixSuggestion: vi.FixSuggestion)
                            : LayoutIssue.Create(
                                ruleId: vi.RuleId,
                                ruleName: vi.RuleName,
                                severity: vi.Severity,
                                controlName: vi.ControlName,
                                controlType: vi.ControlType,
                                detail: vi.Detail,
                                fixSuggestion: vi.FixSuggestion);
                        issues.Add(layoutIssue);
                    }
                }

                // Dispose on this thread BEFORE completing the await, or the awaiting
                // thread's Dispose races with ours and corrupts Control.PropertyStore.
                try { if (!form.IsDisposed) form.Dispose(); } catch { }
                resultTcs.SetResult(new LayoutReport(issues, controls));
            }
            catch (Exception ex)
            {
                exceptionTcs.TrySetResult(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Name = $"LayoutChecker-Visual-{typeof(T).Name}";
        thread.Start();

        var completed = await WaitForAny(resultTcs.Task, exceptionTcs.Task, timeoutSeconds).ConfigureAwait(false);
        if (completed == exceptionTcs.Task) throw await exceptionTcs.Task.ConfigureAwait(false);
        return resultTcs.Task.Result!;
    }

    /// <summary>
    /// Check a form instance with visual analysis (async).
    /// </summary>
    public static async Task<LayoutReport> CheckWithVisualAsync(Form form, VisualAnalysisConfig? visualConfig = null,
        int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds)
    {
        timeoutSeconds = ScaleTimeoutForVisual(visualConfig, timeoutSeconds);
        var resultTcs = new TaskCompletionSource<LayoutReport>();
        var exceptionTcs = new TaskCompletionSource<Exception>();

        Thread thread = new Thread(() =>
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                form.Visible = true; // effective visibility: children report Visible=false until the form is visible
                form.CreateControl();
                form.PerformLayout();

                var stopwatch = Stopwatch.StartNew();
                Thread.Sleep(startupDelayMs);
                Application.DoEvents();

                var controls = WalkWithTabs(form);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                // Capture screenshot
                byte[]? screenshotBytes = null;
                VisualAnalysisResult? visualResult = null;

                if (visualConfig?.Enabled == true)
                {
                    screenshotBytes = ScreenshotCapture.CaptureForm(form);
                    visualResult = HeuristicAnalyzer.Analyze(
                        screenshotBytes, controls, form.Size, DefaultDpiX, DefaultDpiY, visualConfig);

                    // Run vision model if enabled
                    if (visualConfig.Layer == "vision" || visualConfig.Layer == "both")
                    {
                        var visionConfig = visualConfig.Vision;
                        if (visionConfig != null && screenshotBytes != null)
                        {
                            IVisionBackend? backend = null;
                            try
                            {
                                backend = VisionBackendFactory.Create(visionConfig);
                                if (backend.IsReady)
                                {
                                    var img = ScreenshotImage.FromBytes(screenshotBytes);
                                    var vCtx = new VisualContext(img, controls, form.Size, DefaultDpiX, DefaultDpiY, screenshotBytes, visualConfig);
                                    // Run vision analysis with new AnalyzeAsync API
                                    foreach (var question in visionConfig.Questions)
                                    {
                                        try
                                        {
                                            var opt = new VisionAnalyzeOptions { Question = question };
                                            var result = backend.AnalyzeAsync(screenshotBytes, opt, CancellationToken.None).GetAwaiter().GetResult();
                                            if (!string.IsNullOrEmpty(result.Answer))
                                            {
                                                var parsed = VisionAnswerParser.ParseAnswer(result.Answer!, question, vCtx);
                                                foreach (var vi in parsed)
                                                {
                                                    visualResult.Add(vi);
                                                }
                                            }
                                        }
                                        catch (Exception ex)
                                        {
                                            Console.Error.WriteLine($"  [Vision] Question failed: {ex.Message}");
                                        }
                                    }
                                    img.Dispose();
                                }
                                else
                                {
                                    Console.Error.WriteLine($"  [Vision] Backend '{visionConfig.Backend}' reported not ready.");
                                }
                            }
                            catch (VisionBackendException ex)
                            {
                                Console.Error.WriteLine($"  [Vision] Backend error: {ex.Message}");
                            }
                            finally
                            {
                                backend?.Dispose();
                            }
                        }
                    }
                }

                var registry = CreateDefaultRegistry();

                // Store screenshot in context extensions for IRule access
                var ctxExtensions = new Dictionary<string, object?>
                {
                    { "screenshot", screenshotBytes },
                    { "visualResult", visualResult },
                    { "visualConfig", visualConfig }
                };

                var context = new RuleContext(controls, form.Size, DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
                foreach (var (key, value) in ctxExtensions)
                {
                    context.SetExtension(key, value);
                }

                var issues = new List<LayoutIssue>(registry.Execute(context));

                // Add visual issues to the main issue list
                if (visualResult != null && visualResult.HasIssues)
                {
                    foreach (var vi in visualResult.Issues)
                    {
                        var layoutIssue = vi.Region.HasValue
                            ? LayoutIssue.CreateWithRegion(
                                ruleId: vi.RuleId,
                                ruleName: vi.RuleName,
                                severity: vi.Severity,
                                region: vi.Region.Value,
                                controlName: vi.ControlName,
                                controlType: vi.ControlType,
                                detail: vi.Detail,
                                fixSuggestion: vi.FixSuggestion)
                            : LayoutIssue.Create(
                                ruleId: vi.RuleId,
                                ruleName: vi.RuleName,
                                severity: vi.Severity,
                                controlName: vi.ControlName,
                                controlType: vi.ControlType,
                                detail: vi.Detail,
                                fixSuggestion: vi.FixSuggestion);
                        issues.Add(layoutIssue);
                    }
                }

                // Dispose on this thread BEFORE completing the await, or the awaiting
                // thread's Dispose races with ours and corrupts Control.PropertyStore.
                try { if (!form.IsDisposed) form.Dispose(); } catch { }
                resultTcs.SetResult(new LayoutReport(issues, controls));
            }
            catch (Exception ex)
            {
                exceptionTcs.TrySetResult(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Name = $"LayoutChecker-Visual-{form.GetType().Name}";
        thread.Start();

        var completed = await WaitForAny(resultTcs.Task, exceptionTcs.Task, timeoutSeconds).ConfigureAwait(false);
        if (completed == exceptionTcs.Task) throw await exceptionTcs.Task.ConfigureAwait(false);
        return resultTcs.Task.Result!;
    }

    // Vision questions run sequentially, each up to Vision.TimeoutSeconds; the overall
    // check timeout must outlive them or the analysis is killed mid-flight.
    private static int ScaleTimeoutForVisual(VisualAnalysisConfig? visualConfig, int timeoutSeconds)
    {
        if (visualConfig is { Enabled: true } && (visualConfig.Layer == "vision" || visualConfig.Layer == "both")
            && visualConfig.Vision is { } vc)
        {
            var needed = vc.Questions.Count * Math.Max(vc.TimeoutSeconds, 1) + 15;
            return Math.Max(timeoutSeconds, needed);
        }
        return timeoutSeconds;
    }

    private static async Task<Task> WaitForAny(Task t1, Task t2, int timeoutSeconds)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
        return await Task.WhenAny(t1, t2, Task.Delay(int.MaxValue, cts.Token)).ConfigureAwait(false);
    }
}


