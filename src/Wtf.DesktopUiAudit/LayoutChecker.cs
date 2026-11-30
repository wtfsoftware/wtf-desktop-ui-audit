using System.Diagnostics;
using System.Windows.Forms;
using Wtf.DesktopUiAudit.Headless.Rules;
using Wtf.DesktopUiAudit.Rules;
using Wtf.DesktopUiAudit.VisualAnalysis;

namespace Wtf.DesktopUiAudit;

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

    /// <summary>
    /// Walk + visually analyze every visible state of the form: the initial state plus one
    /// capture per TabControl page (a hidden page has no rendered pixels until selected, so
    /// a single screenshot is blind to it). Fills <paramref name="snapshot"/> with the unique
    /// control set for the geometry rules; visual findings are deduplicated across states
    /// (chrome repeats per tab) and tagged "tab=&lt;page&gt;" for page states.
    /// Returns null when visual analysis is disabled.
    /// </summary>
    private static VisualAnalysisResult? WalkAndAnalyzeVisual(Form form, VisualAnalysisConfig? visualConfig,
        out List<ControlRect> snapshot, out byte[]? initialScreenshot)
    {
        var scope = new ControlWalker.NameScope();
        snapshot = new List<ControlRect>();
        var initialUnit = new List<ControlRect>();
        ControlWalker.WalkInto(form, scope, initialUnit);
        snapshot.AddRange(initialUnit);

        if (visualConfig?.Enabled != true)
        {
            RealizeTabPages(form, snapshot, scope); // geometry-only snapshot, same as WalkWithTabs
            initialScreenshot = null;
            return null;
        }

        var merged = new VisualAnalysisResult();
        var seen = new HashSet<string>();
        initialScreenshot = AnalyzeVisualUnit(form, visualConfig, initialUnit, null, merged, seen);
        SweepTabUnits(form, form, visualConfig, snapshot, scope, merged, seen);
        return merged;
    }

    /// <summary>One visual unit: capture current visible state, run heuristic + vision analysis,
    /// dedupe against <paramref name="seen"/>, tag page-state findings. Returns the screenshot.</summary>
    private static byte[] AnalyzeVisualUnit(Form form, VisualAnalysisConfig cfg, List<ControlRect> unitControls,
        string? tabName, VisualAnalysisResult merged, HashSet<string> seen)
    {
        var screenshotBytes = ScreenshotCapture.CaptureForm(form);
        Accumulate(HeuristicAnalyzer.Analyze(
            screenshotBytes, unitControls, form.Size, DefaultDpiX, DefaultDpiY, cfg).Issues);

        if (cfg.Layer == "vision" || cfg.Layer == "both")
        {
            var visionConfig = cfg.Vision;
            if (visionConfig != null)
            {
                IVisionBackend? backend = null;
                try
                {
                    backend = VisionBackendFactory.Create(visionConfig);
                    if (backend.IsReady)
                    {
                        using var img = ScreenshotImage.FromBytes(screenshotBytes);
                        var vCtx = new VisualContext(img, unitControls, form.Size, DefaultDpiX, DefaultDpiY, screenshotBytes, cfg);
                        foreach (var question in visionConfig.Questions)
                        {
                            try
                            {
                                var opt = new VisionAnalyzeOptions { Question = question };
                                var result = backend.AnalyzeAsync(screenshotBytes, opt, CancellationToken.None).GetAwaiter().GetResult();
                                if (result.Answer == ExternalVisionBackend.AnalysisFailedMarker)
                                {
                                    Console.Error.WriteLine(
                                        "  [Vision] Request failed — endpoint must be the full chat-completions URL (…/v1/chat/completions).");
                                }
                                else if (!string.IsNullOrEmpty(result.Answer))
                                {
                                    var parsed = VisionAnswerParser.ParseAnswer(result.Answer!, question, vCtx);
                                    Accumulate(VisionFindingVerifier.Verify(parsed, vCtx, out var refutedFindings));
                                    foreach (var dropped in refutedFindings)
                                        Console.Error.WriteLine(
                                            $"  [Vision] Dropped {dropped.RuleName} ({dropped.ControlName}) — measured geometry refutes it.");
                                }
                            }
                            catch (Exception ex)
                            {
                                Console.Error.WriteLine($"  [Vision] Question failed: {ex.Message}");
                            }
                        }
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
        return screenshotBytes;

        void Accumulate(IEnumerable<VisualIssue> issues)
        {
            foreach (var vi in issues)
            {
                if (!seen.Add($"{vi.RuleId}|{vi.ControlName}|{vi.Detail}")) continue;
                if (tabName != null)
                    vi.Detail += $" [tab:{tabName}]";
                merged.Add(vi);
            }
        }
    }

    /// <summary>Sweep companion of <see cref="RealizeTabPages"/>: selects each page, adds its
    /// subtree to the snapshot and analyzes the whole visible state with a fresh screenshot.</summary>
    private static void SweepTabUnits(Control parent, Form form, VisualAnalysisConfig cfg,
        List<ControlRect> snapshot, ControlWalker.NameScope scope, VisualAnalysisResult merged, HashSet<string> seen)
    {
        foreach (Control c in parent.Controls)
        {
            if (c is TabControl tc)
            {
                var initial = tc.SelectedTab;
                var originalIndex = tc.SelectedIndex;
                foreach (TabPage page in tc.TabPages)
                {
                    if (page != initial)
                    {
                        tc.SelectedTab = page;
                        Thread.Sleep(30);
                        Application.DoEvents();
                        ControlWalker.WalkInto(page, scope, snapshot);
                        var unit = new List<ControlRect>();
                        ControlWalker.WalkInto(form, scope, unit);
                        AnalyzeVisualUnit(form, cfg, unit, page.Name, merged, seen);
                    }
                    SweepTabUnits(page, form, cfg, snapshot, scope, merged, seen);
                }
                if (originalIndex >= 0 && tc.SelectedIndex != originalIndex)
                {
                    tc.SelectedIndex = originalIndex;
                    Application.DoEvents();
                }
            }
            else
            {
                SweepTabUnits(c, form, cfg, snapshot, scope, merged, seen);
            }
        }
    }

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
        int? startupDelayMs = null, int? timeoutSeconds = null, Action<RuleRegistry>? configureRules = null) where T : Form, new()
    {
        return CheckWithVisualAsync<T>(visualConfig, startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds, configureRules).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a form instance with visual analysis enabled.
    /// </summary>
    public static LayoutReport CheckWithVisual(Form form, VisualAnalysisConfig? visualConfig = null,
        int? startupDelayMs = null, int? timeoutSeconds = null, Action<RuleRegistry>? configureRules = null)
    {
        return CheckWithVisualAsync(form, visualConfig, startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds, configureRules).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a form instance using default settings.
    /// </summary>
    public static LayoutReport Check(Form form, int? startupDelayMs = null,
        int? timeoutSeconds = null, RenderOptions? options = null, Action<RuleRegistry>? configureRules = null)
    {
        return CheckAsync(form, startupDelayMs ?? DefaultStartupDelayMs, timeoutSeconds ?? DefaultTimeoutSeconds, options, configureRules).GetAwaiter().GetResult();
    }

    /// <summary>
    /// Check a form instance using default settings (async).
    /// If the form already has its handle created (Visible=true on calling thread),
    /// a fresh instance is created on the STA thread to ensure correct layout.
    /// </summary>
    public static async Task<LayoutReport> CheckAsync(Form form, int startupDelayMs = DefaultStartupDelayMs,
        int timeoutSeconds = DefaultTimeoutSeconds, RenderOptions? options = null, Action<RuleRegistry>? configureRules = null)
    {
        var resultTcs = new TaskCompletionSource<LayoutReport>();
        var exceptionTcs = new TaskCompletionSource<Exception>();

        Thread thread = new Thread(() =>
        {
            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                // Variant mutations must land on the instance that actually lays out
                // (including the one re-created below) BEFORE Visible=true: showing the
                // form fires Load/Shown synchronously, and handlers that measure text or
                // size the window would otherwise run at the base font and freeze the
                // un-scaled geometry, producing bogus clipping in DPI/font variants.
                Form activeForm;
                if (form.IsHandleCreated)
                    activeForm = (Form)Activator.CreateInstance(form.GetType())!;
                else
                    activeForm = form;
                options?.ApplyTo(activeForm);
                activeForm.Visible = true;

                activeForm.CreateControl();
                activeForm.PerformLayout();

                var stopwatch = Stopwatch.StartNew();
                Thread.Sleep(startupDelayMs);
                Application.DoEvents();

                var controls = WalkWithTabs(activeForm);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                var registry = CreateDefaultRegistry();
                configureRules?.Invoke(registry);
                var context = new RuleContext(controls, activeForm.Size, DefaultDpiX, DefaultDpiY, renderTimeMs, registry);
                context.SetExtension("formInfo", BuildFormInfo(activeForm));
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
                context.SetExtension("formInfo", BuildFormInfo(form));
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
                context.SetExtension("formInfo", BuildFormInfo(form));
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
                context.SetExtension("formInfo", BuildFormInfo(form));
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

    /// <summary>Form-level metadata shared with rules via the "formInfo" context extension.</summary>
    private static FormInfo BuildFormInfo(Form form) => new(
        form.FormBorderStyle,
        (form.AcceptButton as Control)?.Name,
        (form.CancelButton as Control)?.Name,
        form.MaximizeBox,
        form.MinimizeBox,
        form.ClientSize);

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
            // UX convention rules
            .Register<TabIndexDuplicatesRule>()
            .Register<MnemonicDuplicatesRule>()
            .Register<InteractiveTabStopOffRule>()
            .Register<DialogDefaultButtonsRule>()
            .Register<DialogButtonPlacementRule>()
            .Register<FontFamilyMixingRule>()
            .Register<FontSizeOutlierRule>()
            .Register<EmptyGroupBoxRule>()
            .Register<LabelFarFromInputRule>()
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

        ApplyHeadlessConfig(registry, config.Headless);

        // Apply profile if specified
        if (config.Profiles?.ContainsKey("default") == true)
            ApplyProfileConfig(registry, config.Profiles["default"]);

        // Apply per-rule severity overrides
        ApplyRuleSeverities(registry, config);

        return registry;
    }

    /// <summary>
    /// Pushes the <c>headless</c> thresholds from .layoutguard.json onto the rules of a
    /// registry: <c>controls.maxControlCount</c> (PERF001), <c>controls.maxDepth</c> (PERF003)
    /// and <c>gapThreshold</c> as the minimum coverage ratio of L003.
    /// </summary>
    public static void ApplyHeadlessConfig(RuleRegistry registry, HeadlessConfig? headless)
    {
        if (headless == null) return;
        var controls = headless.Controls;
        foreach (var rule in registry.All)
        {
            if (rule is ControlCountLimitRule count) count.MaxControls = controls?.MaxControlCount ?? ControlCountLimitRule.DefaultMaxControls;
            else if (rule is DeepNestingRule nest) nest.MaxDepth = controls?.MaxDepth ?? DeepNestingRule.DefaultMaxDepth;
            else if (rule is NoGapsRule gaps) gaps.MinCoverageRatio = headless.GapThreshold / 100.0;
        }
    }

    /// <summary>
    /// Applies the per-rule <c>"rules"</c> severity overrides from .layoutguard.json.
    /// Runs after profiles so individual rules win over a blanket override.
    /// </summary>
    public static void ApplyRuleSeverities(RuleRegistry registry, LintConfig config)
    {
        if (config.RuleSeverities == null) return;
        foreach (var (ruleId, severityStr) in config.RuleSeverities)
        {
            if (Enum.TryParse(severityStr, true, out Severity severity))
            {
                registry.SetSeverity(ruleId, severity);
            }
        }
    }

    /// <summary>
    /// Apply a named profile's settings (severity override + include/exclude filters)
    /// from .layoutguard.json to an existing registry. Used for the "default" profile
    /// by <see cref="CreateConfiguredRegistry"/> and for --profile by the CLI.
    /// </summary>
    public static void ApplyProfileConfig(RuleRegistry registry, ProfileConfig profile)
    {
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
        int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds, Action<RuleRegistry>? configureRules = null) where T : Form, new()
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

                var visualResult = WalkAndAnalyzeVisual(form, visualConfig, out var controls, out var screenshotBytes);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                var registry = CreateDefaultRegistry();
                configureRules?.Invoke(registry);

                // Store screenshot in context extensions for IRule access
                var ctxExtensions = new Dictionary<string, object?>
                {
                    { "screenshot", screenshotBytes },
                    { "visualResult", visualResult },
                    { "visualConfig", visualConfig },
                    { "formInfo", BuildFormInfo(form) }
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
        int startupDelayMs = DefaultStartupDelayMs, int timeoutSeconds = DefaultTimeoutSeconds, Action<RuleRegistry>? configureRules = null)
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

                var visualResult = WalkAndAnalyzeVisual(form, visualConfig, out var controls, out var screenshotBytes);
                var renderTimeMs = (int)stopwatch.ElapsedMilliseconds;

                var registry = CreateDefaultRegistry();
                configureRules?.Invoke(registry);

                // Store screenshot in context extensions for IRule access
                var ctxExtensions = new Dictionary<string, object?>
                {
                    { "screenshot", screenshotBytes },
                    { "visualResult", visualResult },
                    { "visualConfig", visualConfig },
                    { "formInfo", BuildFormInfo(form) }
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
        var completed = await Task.WhenAny(t1, t2, Task.Delay(int.MaxValue, cts.Token)).ConfigureAwait(false);
        if (completed == t1 || completed == t2) return completed;
        // Without this throw the callers fall through to resultTcs.Task.Result and wait
        // forever, making timeoutSeconds a silent no-op.
        throw new TimeoutException($"Layout check exceeded the {timeoutSeconds}s timeout (a form handler may be blocking the STA thread).");
    }
}


