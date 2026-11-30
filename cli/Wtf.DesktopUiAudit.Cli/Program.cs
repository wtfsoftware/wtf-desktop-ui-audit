using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Wtf.DesktopUiAudit;
using Wtf.DesktopUiAudit.CodeFix;
using Wtf.DesktopUiAudit.Contract;
using Wtf.DesktopUiAudit.Reporters;
using Wtf.DesktopUiAudit.Rules;
using Wtf.DesktopUiAudit.Snapshot;
using Wtf.DesktopUiAudit.VisualAnalysis;

namespace Wtf.DesktopUiAudit.Cli;

/// <summary>
/// Entry point for the Wtf.DesktopUiAudit CLI tool. Supports check, fix, report, init,
/// rules, profiles, snapshot, doctor, schema, check-wpf, diff, and trend commands.
/// </summary>
class Program
{
    // public: callable from tests (Program is internal, visible via InternalsVisibleTo)
    public static int Main(string[] args)
    {
        // Redirected stdout is read as raw UTF-8 by CI and agents; the OEM code page
        // (e.g. cp866) mangles report text. No BOM: parsers choke on it.
        try { Console.OutputEncoding = new System.Text.UTF8Encoding(encoderShouldEmitUTF8Identifier: false); }
        catch (IOException) { /* no console attached */ }

        if (args.Length == 0 || args[0] is "--help" or "-h" or "/?")
        {
            PrintHelp();
            return 0;
        }

        if (args[0] is "--version" or "-v" or "/v")
        {
            var version = typeof(Program).Assembly.GetName().Version;
            Console.WriteLine($"wtf-desktop-ui-audit {version?.Major}.{version?.Minor}.{version?.Build}");
            return 0;
        }

        var cmd = args[0].ToLowerInvariant();

        return cmd switch
        {
            "check" or "c" => CmdCheck(args.Skip(1).ToArray()),
            "fix" or "f" => CmdFix(args.Skip(1).ToArray()),
            "report" or "r" => CmdReport(args.Skip(1).ToArray()),
            "init" or "i" => CmdInit(args.Skip(1).ToArray()),
            "rules" or "rl" => CmdRules(),
            "profiles" or "pf" => CmdProfiles(),
            "snapshot" or "snap" => CmdSnapshot(args.Skip(1).ToArray()),
            "doctor" or "d" => CmdDoctor(),
            "schema" or "s" => CmdSchema(),
            "diff" or "df" => CmdDiff(args.Skip(1).ToArray()),
            "trend" or "tr" => CmdTrend(args.Skip(1).ToArray()),
            "check-wpf" or "wpf" => CmdCheckWpf(args.Skip(1).ToArray()),
            "mcp" => RunMcp(),
            _ => HelpWithUnknown(cmd)
        };
    }

    static void PrintHelp()
    {
        Console.WriteLine("wtf-desktop-ui-audit CLI");
        Console.WriteLine("=============================\n");
        Console.WriteLine("Usage: wtf-desktop-ui-audit <command> [options]\n");
        Console.WriteLine("Commands:");
        Console.WriteLine("  check    <dll>              Check a compiled assembly");
        Console.WriteLine("  fix      <dll>              Attempt to fix detected issues");
        Console.WriteLine("  report   <json-file>        Generate HTML report from JSON");
        Console.WriteLine("  init                        Create .layoutguard.json config");
        Console.WriteLine("  init --tests <dll>        Generate an MSTest layout test scaffold");
        Console.WriteLine("  init --agents             Write the AGENTS.md managed block + SKILL.md into .claude/.opencode/.hermes skills dirs");
        Console.WriteLine("  init --mcp                Register 'wtf-desktop-ui-audit mcp' in .mcp.json (Claude standard; prints hints for other harnesses)");
        Console.WriteLine("  rules                       List all rules");
        Console.WriteLine("  profiles                    List all profiles");
        Console.WriteLine("  snapshot <action> <dll>     Manage snapshot baselines");
        Console.WriteLine("  doctor                      System diagnostics");
        Console.WriteLine("  schema                      Print config schema URL");
        Console.WriteLine("  diff     <before> <after>   Compare JSON/SARIF reports (exit 1 if issues added)");
        Console.WriteLine("  trend    [--runs N]         Show check-run history (.layoutguard/metrics.json)");
        Console.WriteLine("  check-wpf <xaml>            Check a WPF XAML file");
        Console.WriteLine("  mcp                         Run an MCP stdio server (JSON-RPC over stdin/stdout)");
    }

    /// <summary>
    /// The <c>mcp</c> command: MCP servers must not print anything else to stdout
    /// (every line is a protocol frame), so the banner goes to stderr.
    /// </summary>
    static int RunMcp()
    {
        Console.Error.WriteLine("wtf-desktop-ui-audit MCP server on stdio (Ctrl+C to stop)");
        McpServer.RunStdio();
        return 0;
    }

    static int HelpWithUnknown(string cmd)
    {
        Console.WriteLine($"Error: Unknown command '{cmd}'. Run without arguments for help.");
        return 1;
    }

    /// <summary>
    /// Checks one or more Forms inside a compiled assembly for layout issues.
    /// Loads all public Form types, instantiates them headlessly, and runs
    /// the 10 headless layout rules against each.
    /// </summary>
    internal static int CmdCheck(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h")
        {
            Console.WriteLine("Usage: wtf-desktop-ui-audit check <dll> [options]");
            Console.WriteLine();
            Console.WriteLine("Options:");
            Console.WriteLine("  --profile <name>   Use a rule profile (strict, relaxed, a11y, ux, ...)");
            Console.WriteLine("  --fail-on <level>  Exit 1 on issues at or above this level: any, warning, error (default: any)");
            Console.WriteLine("  --format <fmt>     Output format: console, summary, json, html, sarif, junit, github-actions, gitlab");
            Console.WriteLine("  --output <path>    Output file path");
            Console.WriteLine("  --baseline-dir <dir>  Snapshot baseline directory");
            Console.WriteLine("  --visual           Final pass: screenshot analysis when all variants are error-free");
            Console.WriteLine("  --dpi 96,120,144        Render each DPI variant (font-scale emulation, dpi/96)");
            Console.WriteLine("  --font-scale 1.0,1.5    Render each font-size variant");
            Console.WriteLine("  --pseudo-locale    Inflate control texts ~40% to catch localization overflow");
            Console.WriteLine("  --rtl              Render right-to-left");
            Console.WriteLine("  --form <A,B>       Only check these Form type names");
            Console.WriteLine("  --changed          Only check forms from .cs files changed in git diff (tracked files)");
            Console.WriteLine("  --exclude-rules    Disable rule ids for this run (comma-separated, globs ok): A11y002,L00*");
            Console.WriteLine("  --screenshot <dir> Write a PNG per form (named <Form>@dpi=<d>;fs=<s>.png with a matrix) for visual review");
            Console.WriteLine("  --baseline <path>  Gate on issues ADDED vs a stored baseline report (first run captures it).");
            Console.WriteLine("                     Default: \"baseline\" key in .layoutguard.json. Exit 1 only on regressions.");
            Console.WriteLine("  --update-baseline  Accept current results as the new baseline (full-assembly runs only)");
            Console.WriteLine("  --note <text>      Why this baseline change is intentional (journaled in baseline.log next to it)");
            return 0;
        }

        var dllPath = args[0];
        if (!File.Exists(dllPath))
        {
            Console.Error.WriteLine($"Error: DLL not found: {dllPath}");
            return 1;
        }

        var profile = default(string);
        var format = "console";
        var output = default(string);
        var baselineDir = default(string);
        var visual = false;
        var dpis = new List<int> { 96 };
        var fontScales = new List<float> { 1f };
        var pseudoLocale = false;
        var rtl = false;
        var failOn = default(string);
        var changed = false;
        var screenshotDir = default(string);
        var excludeRules = default(string);
        var baselineOpt = default(string);
        var updateBaseline = false;
        var note = default(string);
        var formFilter = new List<string>();

        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "--profile" && i + 1 < args.Length) profile = args[++i];
            else if (args[i] == "--format" && i + 1 < args.Length) format = args[++i];
            else if (args[i] == "--output" && i + 1 < args.Length) output = args[++i];
            else if (args[i] == "--baseline-dir" && i + 1 < args.Length) baselineDir = args[++i];
            else if (args[i] is "--visual" or "--visual-analysis") visual = true;
            else if (args[i] == "--dpi" && i + 1 < args.Length)
            {
                if (!TryParseList(args[++i], s => int.TryParse(s, out var v) ? v : -1, out dpis) || dpis.Any(d => d < 96))
                {
                    Console.Error.WriteLine("Error: --dpi expects comma-separated DPIs >= 96, e.g. 96,120,144");
                    return 1;
                }
            }
            else if (args[i] == "--font-scale" && i + 1 < args.Length)
            {
                if (!TryParseList(args[++i], s => float.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, out var v) && v > 0 ? v : -1f, out fontScales))
                {
                    Console.Error.WriteLine("Error: --font-scale expects comma-separated factors > 0, e.g. 1.0,1.5");
                    return 1;
                }
            }
            else if (args[i] == "--pseudo-locale") pseudoLocale = true;
            else if (args[i] == "--rtl") rtl = true;
            else if (args[i] == "--form" && i + 1 < args.Length)
                formFilter.AddRange(args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            else if (args[i] == "--changed") changed = true;
            else if (args[i] == "--exclude-rules" && i + 1 < args.Length) excludeRules = args[++i];
            else if (args[i] == "--screenshot" && i + 1 < args.Length) screenshotDir = args[++i];
            else if (args[i] == "--baseline" && i + 1 < args.Length) baselineOpt = args[++i];
            else if (args[i] == "--update-baseline") updateBaseline = true;
            else if (args[i] == "--note" && i + 1 < args.Length) note = args[++i];
            else if (args[i] == "--fail-on" && i + 1 < args.Length)
            {
                failOn = args[++i].ToLowerInvariant();
                if (failOn is not ("any" or "warning" or "error"))
                {
                    Console.Error.WriteLine("Error: --fail-on expects any, warning or error");
                    return 1;
                }
            }
        }

        // Project config (.layoutguard.json) loaded once: baseline key, headless settings,
        // severities and check params all read from this instance.
        var projectConfigPath = LintConfig.Discover(Directory.GetCurrentDirectory());
        LintConfig? projectConfig = projectConfigPath != null ? LintConfig.Load(projectConfigPath) : null;
        // Baseline gating (jest pattern): --baseline path, else "baseline" key in .layoutguard.json.
        var baselinePath = baselineOpt ?? projectConfig?.Baseline;
        // A scoped retake would silently drop unchecked forms' issues from the baseline.
        if (updateBaseline && (changed || formFilter.Count > 0))
        {
            Console.Error.WriteLine("Error: --update-baseline must run the full assembly (no --form/--changed).");
            return 1;
        }

        // Resolve --profile once: built-in names map to RuleProfile, anything else is a
        // named profile in .layoutguard.json. Unknown names fail loudly — silently ignoring
        // the flag was the original bug.
        Action<RuleRegistry>? configureRules = null;
        if (profile is not null)
        {
            RuleProfile? builtin = profile.ToLowerInvariant() switch
            {
                "strict" => RuleProfile.Strict,
                "relaxed" => RuleProfile.Relaxed,
                "a11y" or "accessibility" => RuleProfile.Accessibility,
                "performance" => RuleProfile.Performance,
                "layout-only" or "layoutonly" => RuleProfile.LayoutOnly,
                "ux" => RuleProfile.Ux,
                _ => null,
            };
            if (builtin is { } bp)
            {
                configureRules = r => r.ApplyProfile(bp);
            }
            else
            {
                var profileCfgPath = LintConfig.Discover(Directory.GetCurrentDirectory());
                var named = profileCfgPath != null
                    ? LintConfig.Load(profileCfgPath).Profiles?.GetValueOrDefault(profile)
                    : null;
                if (named is null)
                {
                    Console.Error.WriteLine(
                        $"Error: unknown profile '{profile}'. Built-in: strict, relaxed, a11y, performance, layout-only, ux; " +
                        "or define it under \"profiles\" in .layoutguard.json");
                    return 1;
                }
                configureRules = r => LayoutChecker.ApplyProfileConfig(r, named);
            }
        }

        // --exclude-rules composes with the profile: ExcludeRules filters rule ids
        // (glob, comma-separated), the profile toggles IsEnabled — both apply in Enabled.
        if (excludeRules is not null)
            configureRules += r => r.ExcludeRules(excludeRules);

        // "headless" thresholds and per-rule "rules" severities (.layoutguard.json) apply to
        // every CLI check, not just library users of CreateConfiguredRegistry. Severities are
        // chained after profile/exclude so individual rules win, as on the library path.
        if (projectConfig != null)
        {
            configureRules += r => LayoutChecker.ApplyHeadlessConfig(r, projectConfig.Headless);
            configureRules += r => LayoutChecker.ApplyRuleSeverities(r, projectConfig);
        }

        // "headless.startupDelayMs"/"timeoutSeconds" drive the render wait and per-form
        // timeout of every check (defaults equal the checker's own, so verdicts don't shift).
        var checkStartupDelayMs = projectConfig?.Headless?.StartupDelayMs;
        var checkTimeoutSeconds = projectConfig?.Headless?.TimeoutSeconds;

        // Config suppressions (.layoutguard.json "suppress"): filtered before reporters,
        // diff and exit-code, so baselines never see suppressed issues.
        var suppressions = LoadSuppressions();
        var suppressedCount = 0;

        // DPI×font-scale matrix; DPI is emulated as a font multiplier (per-process DPI is
        // not controllable in headless CI). shortcut: font emulation only; revisit if a
        // DPI-accurate simulation lands (SetThreadDpiHostingBehavior on scaling systems).
        var matrixOn = dpis.Count > 1 || fontScales.Count > 1;
        var variants = new List<RenderOptions?>();
        foreach (var dpi in dpis.Distinct())
            foreach (var fs in fontScales.Distinct())
                variants.Add(matrixOn
                    ? new RenderOptions
                    {
                        FontScale = dpi / 96f * fs,
                        PseudoLocale = pseudoLocale,
                        RightToLeft = rtl,
                        ContextLabel = $"dpi={dpi};fs={fs}"
                    }
                    : pseudoLocale || rtl
                        ? new RenderOptions { PseudoLocale = pseudoLocale, RightToLeft = rtl }
                        : null);

        if (visual)
            Console.Error.WriteLine("Visual analysis runs as a final pass once per form, only when every checked variant is error-free");

        // shortcut: no explicit Unload; the context is collectible and the process is short-lived
        var targetPath = Path.GetFullPath(dllPath);
        var loadContext = new TargetLoadContext(Path.GetDirectoryName(targetPath)!);
        var assembly = loadContext.LoadFromAssemblyPath(targetPath);

        VisualAnalysisConfig? visualConfig = null;
        if (visual)
        {
            visualConfig = projectConfig?.Visual;
            if (visualConfig?.Enabled != true)
                Console.Error.WriteLine("Warning: --visual set but no enabled \"visual\" section found in .layoutguard.json");
        }

        var forms = assembly.GetTypes().Where(t =>
            typeof(Form).IsAssignableFrom(t) && !t.IsAbstract && t.IsPublic).ToList();

        if (!forms.Any())
        {
            Console.Error.WriteLine("Error: No public Form types found in assembly");
            return 1;
        }

        // --form/--changed: an agent loop must check only the forms it just touched —
        // a full-assembly STA run costs seconds per form and nobody re-runs it willingly.
        if (changed)
        {
            if (!TryGitChangedFormNames(out var gitNames)) return 1;
            formFilter.AddRange(gitNames);
        }
        if (formFilter.Count > 0)
        {
            var wanted = new HashSet<string>(formFilter, StringComparer.OrdinalIgnoreCase);
            forms = forms.Where(t => wanted.Contains(t.Name)).ToList();
            if (forms.Count == 0)
            {
                Console.Error.WriteLine(
                    $"Error: no public forms match --form/--changed: {string.Join(", ", formFilter.Distinct())}");
                return 1;
            }
        }

        var allReports = new List<LayoutReport>();
        foreach (var formType in forms)
        {
            // Forms with DI/config constructors cannot be instantiated headlessly —
            // give the user a convention hook, and report a one-line skip otherwise.
            var hasParameterlessCtor = formType.GetConstructor(Type.EmptyTypes) != null;
            var factory = formType.GetMethod("CreateForLayoutCheck",
                BindingFlags.Public | BindingFlags.Static, null, Type.EmptyTypes, null);
            if (!hasParameterlessCtor && factory == null)
            {
                Console.Error.WriteLine(
                    $"Skipped {formType.Name}: no parameterless constructor and no public static Form CreateForLayoutCheck().");
                continue;
            }
            // --visual is a final pass on the BASE rendering (CheckWithVisual takes no render
            // options), so it runs once per form - not once per variant - and only when every
            // variant the geometry rules checked was error-free (it is slow and finds polish issues).
            var formReports = new List<LayoutReport>();
            var formElapsedMs = new List<int>();
            var baseIdx = -1;
            var blockedErrors = 0;
            foreach (var variant in variants)
            {
                try
                {
                    var form = hasParameterlessCtor
                        ? (Form)Activator.CreateInstance(formType)!
                        : (Form)factory!.Invoke(null, null)!;
                    // Visual check runs the form on its own STA thread; creating the handle
                    // here (main thread) makes GDI rendering cross-thread and crash randomly.
                    // For render variants we keep the handle un-created so Check runs on THIS
                    // instance and ApplyTo mutations are not lost to re-creation.
                    if (variant is null)
                    {
                        form.CreateControl();
                        Thread.Sleep(200);
                        Application.DoEvents();
                    }

                    var swCheck = System.Diagnostics.Stopwatch.StartNew();
                    var report = variant is null
                        ? LayoutChecker.Check(form, startupDelayMs: checkStartupDelayMs, timeoutSeconds: checkTimeoutSeconds, configureRules: configureRules)
                        : LayoutChecker.Check(form, startupDelayMs: checkStartupDelayMs, timeoutSeconds: checkTimeoutSeconds, options: variant, configureRules: configureRules);

                    if (visual && report.HasErrors && blockedErrors == 0)
                        blockedErrors = report.ErrorCount;
                    if (variant is null)
                        baseIdx = formReports.Count;
                    formReports.Add(report);
                    formElapsedMs.Add((int)swCheck.ElapsedMilliseconds);
                    form.Dispose();
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine($"Error checking {formType.Name}: {ex}");
                }
            }

            if (visual)
            {
                if (blockedErrors > 0)
                {
                    Console.Error.WriteLine(
                        $"Visual pass skipped for {formType.Name}: fix {blockedErrors} error(s) first.");
                }
                else if (formReports.Count > 0)
                {
                    try
                    {
                        var form = hasParameterlessCtor
                            ? (Form)Activator.CreateInstance(formType)!
                            : (Form)factory!.Invoke(null, null)!;
                        var swVisual = System.Diagnostics.Stopwatch.StartNew();
                        var visualReport = LayoutChecker.CheckWithVisual(form, visualConfig, startupDelayMs: checkStartupDelayMs, timeoutSeconds: checkTimeoutSeconds, configureRules: configureRules);
                        form.Dispose();
                        // The visual report contains the base-rendering geometry issues, so it
                        // replaces the base variant's report; with the matrix on there is no base
                        // variant and it is appended as an extra report instead.
                        if (baseIdx >= 0)
                            formReports[baseIdx] = visualReport;
                        else
                            formReports.Add(visualReport);
                        formElapsedMs.Add((int)swVisual.ElapsedMilliseconds);
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"Error checking {formType.Name}: {ex}");
                    }
                }
            }

            for (int r = 0; r < formReports.Count; r++)
            {
                var (formReport, n) = ApplySuppressions(formReports[r], suppressions, formType.Name);
                suppressedCount += n;
                allReports.Add(formReport);
                try { TrendReporter.RecordRun(formReport, formType.Name, formElapsedMs[r]); }
                catch { /* trend recording must never fail a check */ }
            }

            if (screenshotDir != null)
                TryCaptureFormScreenshots(formType, hasParameterlessCtor, factory, variants, matrixOn, screenshotDir);
        }

        if (!allReports.Any())
        {
            Console.Error.WriteLine("Error: Could not check any forms");
            return 1;
        }

        var merged = MergeReports(allReports);

        switch (format)
        {
            case "summary":
            {
                var summary = SummaryReporter.Serialize(merged);
                if (output != null) File.WriteAllText(output, summary);
                else Console.Write(summary);
                break;
            }
            case "json":
                if (output != null)
                    JsonReporter.Save(merged, output, baselinePath: baselinePath);
                else
                    Console.WriteLine(JsonReporter.Serialize(merged, baselinePath: baselinePath));
                break;
            case "html":
                HtmlReporter.Save(merged, output ?? Path.ChangeExtension(dllPath, ".html"));
                Console.WriteLine($"HTML report saved: {output}");
                break;
            case "sarif":
                SarifReporter.Save(merged, output ?? Path.ChangeExtension(dllPath, ".sarif.json"));
                Console.WriteLine($"SARIF report saved: {output}");
                break;
            case "junit":
                JUnitXmlReporter.Save(merged, output ?? Path.ChangeExtension(dllPath, ".junit.xml"));
                Console.WriteLine($"JUnit report saved: {output}");
                break;
            case "github-actions":
                // ::error::/::warning:: annotations on stdout, or to $GITHUB_STEP_SUMMARY via --output
                if (output != null) GitHubActionsReporter.ReportFile(merged, output);
                else GitHubActionsReporter.Report(merged);
                break;
            case "gitlab":
                GitLabReporter.Save(merged, output ?? "gl-code-quality-report.json");
                Console.WriteLine($"GitLab code-quality report saved: {output ?? "gl-code-quality-report.json"}");
                break;
            default:
                ConsoleReporter.Report(merged);
                break;
        }

        if (suppressedCount > 0 && format is not ("json" or "sarif" or "junit" or "gitlab"))
            Console.WriteLine($"suppressed: {suppressedCount} issue(s) by \"suppress\" in .layoutguard.json");

        // Baseline is the verdict: pre-existing issues are tolerated, added ones are not.
        int verdict;
        if (baselinePath is not null)
        {
            if (!File.Exists(baselinePath))
            {
                var blDir = Path.GetDirectoryName(Path.GetFullPath(baselinePath));
                if (blDir.Length > 0) Directory.CreateDirectory(blDir);
                JsonReporter.Save(merged, baselinePath);
                Console.WriteLine($"Baseline created: {baselinePath}");
                JournalBaselineUpdate(baselinePath, note);
                verdict = 0;
            }
            else
            {
                var baselineReport = default(LayoutReport);
                try { baselineReport = LoadReport(baselinePath); }
                catch (Exception ex) { Console.Error.WriteLine($"Error parsing baseline: {ex.Message}"); }
                if (baselineReport is null) verdict = 1;
                else
                {
                    var (added, removed, unchangedCount) = ReportDiff.Compare(baselineReport, merged);
                    Console.WriteLine($"Baseline {baselinePath}: +{added.Count} added, -{removed.Count} removed, {unchangedCount} unchanged");
                    foreach (var issue in added)
                        Console.WriteLine($"  + [{issue.RuleId}] {issue.RuleName} @ {issue.ControlName}: {issue.Detail}");
                    if (updateBaseline)
                    {
                        JsonReporter.Save(merged, baselinePath);
                        Console.WriteLine($"Baseline updated: {baselinePath}");
                        JournalBaselineUpdate(baselinePath, note);
                        verdict = 0;
                    }
                    else if (added.Count > 0)
                    {
                        Console.WriteLine($"Regressions vs baseline. Fix them, or re-take: wtf-desktop-ui-audit check <dll> --baseline {baselinePath} --update-baseline --note \"<why this baseline change is intentional>\"");
                        verdict = 1;
                    }
                    else verdict = 0;
                }
            }
        }
        else verdict = failOn switch
        {
            "error" => merged.Issues.Any(i => i.Severity == Severity.Error) ? 1 : 0,
            "warning" => merged.Issues.Any(i => i.Severity is Severity.Error or Severity.Warning) ? 1 : 0,
            _ => merged.Issues.Count > 0 ? 1 : 0,
        };

        TryAppendStepSummary(merged, baselinePath);
        return verdict;
    }

    /// <summary>
    /// Every deliberate move of the ratchet (baseline created or re-taken) is journaled as a
    /// JSONL line in baseline.log next to the file: the new baseline's sha256 and the --note
    /// that justifies it ("&lt;none&gt;" when re-taken silently). Reviewers watch this log in PR diffs.
    /// </summary>
    static void JournalBaselineUpdate(string baselinePath, string? note)
    {
        var entry = new JsonObject
        {
            ["at"] = DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'"),
            ["type"] = "baseline-update",
            ["variant"] = null,
            ["note"] = string.IsNullOrWhiteSpace(note) ? "<none>" : note.Trim(),
            ["sha256"] = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(baselinePath))).ToLowerInvariant(),
        };
        var logPath = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(baselinePath))!, "baseline.log");
        try { File.AppendAllText(logPath, entry.ToJsonString() + "\n"); }
        catch (Exception ex) { Console.Error.WriteLine($"Warning: baseline journal not written: {ex.Message}"); }
    }

    /// <summary>Adds the contract table + compact JSON to the GitHub Actions job summary
    /// when the runner provides $GITHUB_STEP_SUMMARY; a summary failure never flips the gate.</summary>
    static void TryAppendStepSummary(LayoutReport merged, string? baselinePath)
    {
        var summaryPath = Environment.GetEnvironmentVariable("GITHUB_STEP_SUMMARY");
        if (string.IsNullOrEmpty(summaryPath)) return;
        try
        {
            File.AppendAllText(summaryPath,
                AgentContract.StepSummary(AgentContract.Build(merged, merged.IsPass ? "pass" : "fail", baselinePath)) + "\n");
        }
        catch (Exception ex) { Console.Error.WriteLine($"Warning: step summary not written: {ex.Message}"); }
    }

    /// <summary>Reads the "suppress" section of .layoutguard.json when one is discoverable.</summary>
    static List<SuppressionEntry>? LoadSuppressions()
    {
        var cfgPath = LintConfig.Discover(Directory.GetCurrentDirectory());
        return cfgPath != null ? LintConfig.Load(cfgPath).Suppressions : null;
    }

    /// <summary>Drops suppressed issues; returns the (possibly new) report and how many were dropped.</summary>
    static (LayoutReport Report, int Suppressed) ApplySuppressions(LayoutReport report, List<SuppressionEntry>? sup, string? formName)
    {
        if (sup is not { Count: > 0 }) return (report, 0);
        var kept = report.Issues.Where(i => !sup.Any(s => s.Matches(i, formName))).ToList();
        var n = report.TotalCount - kept.Count;
        return n > 0 ? (new LayoutReport(kept, report.Controls), n) : (report, 0);
    }

    /// <summary>
    /// Applies pattern-based code fixes (WFL001-WFL005, UX001, A11y009) directly to .cs source files.
    /// Writes are atomic (temp file + move). Modes: --diff prints a unified diff and never writes;
    /// --apply prints the diff and writes; --dry-run keeps the legacy text preview; no flags = apply.
    /// </summary>
    internal static int CmdFix(string[] args)
    {
        Console.WriteLine("Usage: wtf-desktop-ui-audit fix <file.cs|directory> [--diff | --apply | --dry-run]");
        if (args.Length == 0 || args[0] is "--help" or "-h") return 0;

        var dryRun = args.Contains("--dry-run");
        var showDiff = args.Contains("--diff") || args.Contains("--apply");
        var write = !dryRun && (!args.Contains("--diff") || args.Contains("--apply"));
        var path = args[0];
        List<string> files;
        if (Directory.Exists(path))
            files = Directory.EnumerateFiles(path, "*.cs", SearchOption.AllDirectories)
                .Where(f => !f.Contains("\\bin\\") && !f.Contains("\\obj\\")).ToList();
        else if (File.Exists(path))
            files = new List<string> { path };
        else
        {
            Console.Error.WriteLine($"Error: path not found: {path}");
            return 1;
        }

        var fixedCount = 0;
        foreach (var file in files)
        {
            var original = File.ReadAllText(file);
            var result = CodeFixEngine.FixAll(original);
            if (!result.Applied || result.NewSource == null) continue;

            fixedCount++;
            Console.WriteLine($"{(write ? "fixed" : dryRun ? "[dry-run] would fix" : "[diff] would fix")}: {file} ({result.Description})");
            if (showDiff) Console.WriteLine(UnifiedDiff.Text(file, original, result.NewSource));
            if (write)
            {
                var temp = file + ".wflint.tmp";
                File.WriteAllText(temp, result.NewSource);
                File.Move(temp, file, overwrite: true);
            }
        }
        Console.WriteLine($"{fixedCount} file(s) {(write ? "fixed" : "would be fixed")} out of {files.Count} scanned.");
        return 0;
    }

    /// <summary>
    /// Converts a JSON check report into a standalone HTML file for sharing.
    /// Reads the JSON via <see cref="JsonReporter.Parse"/> and writes HTML via <see cref="HtmlReporter"/>.
    /// </summary>
    static int CmdReport(string[] args)
    {
        Console.WriteLine("Report command: convert check JSON to HTML.");
        Console.WriteLine("Usage: wtf-desktop-ui-audit report <json-file> --output <html-file>");
        if (args.Length == 0 || args[0] is "--help" or "-h") return 0;
        var jsonPath = args[0];
        var output = "report.html";
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "--output" && i + 1 < args.Length) output = args[++i];
        }
        if (!File.Exists(jsonPath))
        {
            Console.Error.WriteLine($"Error: JSON file not found: {jsonPath}");
            return 1;
        }
        var json = File.ReadAllText(jsonPath);
        // Deserialize JSON to LayoutReport and generate HTML
        var report = JsonReporter.Parse(json);
        HtmlReporter.Save(report, output);
        Console.WriteLine($"HTML report saved: {output}");
        return 0;
    }

    /// <summary>
    /// Creates a <c>.layoutguard.json</c> config file in the current directory
    /// with default profiles (strict, relaxed, a11y) and severity mappings.
    /// Skips creation if the file already exists.
    /// </summary>
    static int CmdInit(string[] args)
    {
        var testsIdx = Array.IndexOf(args, "--tests");
        if (testsIdx >= 0) return CmdInitTests(args, testsIdx + 1);

        // --agents and --mcp are independent installs and may be combined.
        var hasAgents = args.Contains("--agents");
        var hasMcp = args.Contains("--mcp");
        if (hasAgents || hasMcp)
        {
            var exit = 0;
            if (hasAgents)
                exit |= AgentsBlock.Install(Directory.GetCurrentDirectory());
            if (hasMcp)
                exit |= McpConfig.Install(Directory.GetCurrentDirectory());
            return exit;
        }

        var configFile = ".layoutguard.json";
        if (File.Exists(configFile))
        {
            Console.WriteLine($"Config file already exists: {configFile}");
            return 0;
        }

        var config = new Dictionary<string, object>
        {
            { "version", "2.0" },
            { "baseline", ".layoutguard/baseline.json" },
            { "profiles", new Dictionary<string, object>
                {
                    { "strict", new Dictionary<string, object> { { "severityOverride", "error" } } },
                    { "relaxed", new Dictionary<string, object> { { "autoSizeCorrect", "info" } } },
                    { "a11y", new Dictionary<string, object> { { "includeRules", new[] { "L*", "A11y*" } } } }
                }
            }
        };

        var json = System.Text.Json.JsonSerializer.Serialize(config, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(configFile, json);
        Console.WriteLine($"Config file created: {configFile}");
        Console.WriteLine();
        Console.WriteLine("Severity mappings:");
        Console.WriteLine("  L001-L010     -> error");
        Console.WriteLine("  A11y001-A11y006 -> warning");
        Console.WriteLine("  PERF001-PERF003 -> info");
        Console.WriteLine("  VIS001-VIS003 -> warning");
        Console.WriteLine("  VIS004        -> error");
        Console.WriteLine("  VIS005-VIS006 -> info");
        return 0;
    }

    /// <summary>
    /// Generates an MSTest file with one PassLayout test per Form in the target assembly
    /// (F4: <c>wtf-desktop-ui-audit init --tests &lt;dll&gt; [--namespace ns] [--output file]</c>).
    /// </summary>
    static int CmdInitTests(string[] args, int afterIndex)
    {
        var rest = args.Skip(afterIndex).Where(a => a != "--tests").ToArray();
        if (rest.Length == 0 || rest[0] is "--help" or "-h")
        {
            Console.WriteLine("Usage: wtf-desktop-ui-audit init --tests <dll> [--namespace <ns>] [--output <file>]");
            Console.WriteLine("  Generates an MSTest class with one PassLayout().AssertPass() test per public Form.");
            return 0;
        }

        var dllPath = rest[0];
        if (!File.Exists(dllPath))
        {
            Console.Error.WriteLine($"Error: DLL not found: {dllPath}");
            return 1;
        }

        var testNamespace = default(string);
        var output = "WtfDesktopUiAuditTests.cs";
        for (int i = 1; i < rest.Length; i++)
        {
            if (rest[i] == "--namespace" && i + 1 < rest.Length) testNamespace = rest[++i];
            else if (rest[i] == "--output" && i + 1 < rest.Length) output = rest[++i];
        }

        // shortcut: no explicit Unload; the context is collectible and the process is short-lived
        var targetPath = Path.GetFullPath(dllPath);
        var loadContext = new TargetLoadContext(Path.GetDirectoryName(targetPath)!);
        var assembly = loadContext.LoadFromAssemblyPath(targetPath);

        var formNames = assembly.GetTypes()
            .Where(t => typeof(Form).IsAssignableFrom(t) && !t.IsAbstract && t.IsPublic
                        && t.GetConstructor(Type.EmptyTypes) != null)
            .Select(t => t.FullName!)
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

        if (formNames.Count == 0)
        {
            Console.Error.WriteLine("Error: no public non-abstract Forms with a parameterless constructor found");
            return 1;
        }

        testNamespace ??= SanitizeNamespace(Path.GetFileNameWithoutExtension(targetPath)) + ".LayoutTests";
        File.WriteAllText(output, TestScaffold.Generate(formNames, testNamespace));
        Console.WriteLine($"Test scaffold created: {output} ({formNames.Count} Form(s), namespace {testNamespace})");
        return 0;
    }

    private static string SanitizeNamespace(string name)
    {
        var cleaned = new string(name.Select((c, i) => char.IsLetterOrDigit(c) || c == '_' ? (i == 0 && char.IsDigit(c) ? '_' : c) : '_').ToArray());
        return string.IsNullOrEmpty(cleaned) ? "Wtf.DesktopUiAudit" : cleaned;
    }

    /// <summary>
    /// Prints a full table of all detected layout, accessibility, performance,
    /// WPF, Avalonia, and visual-analysis rules with their diagnostic IDs,
    /// severity levels, and one-line descriptions.
    /// </summary>
    internal static int CmdRules()
    {
        Console.WriteLine("wtf-desktop-ui-audit Rules");
        Console.WriteLine("==============================\n");
        Console.WriteLine("  L001  NoOverlaps              Error    Visible controls overlap");
        Console.WriteLine("  L002  NoClipping              Error    Control extends beyond parent");
        Console.WriteLine("  L003  NoGaps                  Warning  Empty zones > 20%");
        Console.WriteLine("  L004  ScrollAccessible        Warning  Content not scroll-accessible");
        Console.WriteLine("  L005  DockHierarchy           Warning  Multiple Dock=Fill siblings");
        Console.WriteLine("  L006  AutoSizeCorrect         Info       Zero/negative control size");
        Console.WriteLine("  L007  MinimumSize             Warning  Control below 24px threshold");
        Console.WriteLine("  L008  TlpOverflow             Error    Child overflows TableLayoutPanel");
        Console.WriteLine("  L009  TlpAutoSizeConflict     Warning  AutoSize conflicts with fixed cell");
        Console.WriteLine("  L010  TlpDockConflict         Warning  Conflicting dock styles in TLP");
        Console.WriteLine("  A11y001 TabOrderAlignment     Warning  Tab order mismatch");
        Console.WriteLine("  A11y002 EmptyAccessibleName   Warning  Missing AccessibleName");
        Console.WriteLine("  A11y003 LowContrastColor      Error    WCAG AA contrast violation");
        Console.WriteLine("  A11y004 SmallInteractiveTarget Warning   Touch target < 24x24px");
        Console.WriteLine("  A11y005 MissingLabel          Error    Input without associated Label");
        Console.WriteLine("  A11y006 FontTooSmall          Warning  Font < 9pt");
        Console.WriteLine("  UX001 TabIndexDuplicates      Warning  Tabbable siblings share TabIndex");
        Console.WriteLine("  UX002 MnemonicDuplicates      Warning  Same Alt+key in one container");
        Console.WriteLine("  UX003 InteractiveTabStopOff   Warning  Visible input excluded from tab chain");
        Console.WriteLine("  UX004 DialogDefaultButtons    Warning  OK/Cancel without AcceptButton/CancelButton");
        Console.WriteLine("  UX005 DialogButtonPlacement   Warning  Dialog buttons off the Win convention");
        Console.WriteLine("  UX006 FontFamilyMixing        Warning  Siblings of one type mix font families");
        Console.WriteLine("  UX007 FontSizeOutlier         Info       Font size deviates from siblings");
        Console.WriteLine("  UX008 EmptyGroupBox           Info       GroupBox without visible children");
        Console.WriteLine("  UX009 LabelFarFromInput       Info       Nearest label > 60 px from input");
        Console.WriteLine("  PERF001 ControlCountLimit     Warning  > 100 controls on form");
        Console.WriteLine("  PERF002 RenderTimeLimit       Warning  > 500ms render time");
        Console.WriteLine("  PERF003 DeepNesting           Warning  > 8 levels deep");
        Console.WriteLine();
        Console.WriteLine("  WPF Rules:");
        Console.WriteLine("  WPF001  AlignmentConflict     Warning  Conflicting alignment in Grid/StackPanel");
        Console.WriteLine("  WPF002  MarginOverflow        Warning  Excessive margins (>50px)");
        Console.WriteLine("  WPF003  CanvasDetachment      Error    Controls at Canvas origin without position");
        Console.WriteLine("  WPF004  ControlOverlap        Error    Interactive controls overlap (clicks stolen)");
        Console.WriteLine("  WPF005  MissingAutomationName Warning  Interactive control with no UIA name or ToolTip");
        Console.WriteLine();
        Console.WriteLine("  Avalonia Rules:");
        Console.WriteLine("  AVAL001 AlignmentConflict     Warning  Conflicting alignment in Grid/StackPanel");
        Console.WriteLine("  AVAL002 MarginOverflow        Warning  Excessive margins (>50px)");
        Console.WriteLine("  AVAL003 CanvasDetachment      Error    Controls at Canvas origin without position");
        Console.WriteLine();
        Console.WriteLine("  Visual Analysis Rules:");
        Console.WriteLine("  VIS001  EmptyArea             Warning  Significant empty zones in screenshot");
        Console.WriteLine("  VIS002  TextOverflow          Warning  Text clipped beyond control bounds");
        Console.WriteLine("  VIS003  Misalignment          Info       Controls not aligned to grid");
        Console.WriteLine("  VIS004  ColorContrast         Warning  Low foreground/background contrast");
        Console.WriteLine("  VIS005  VisualClipping        Error    Content clipped beyond visible area");
        Console.WriteLine("  VIS006  DensityAnomaly        Info       Unusual control density pattern");
        Console.WriteLine("  VIS007  VisionFinding         Warning  VLM-reported issue, verified against geometry");
        Console.WriteLine("  VIS008  GroundingBox          Info       VLM grounding bounding box annotation");
        Console.WriteLine("  VIS009  TextTruncated         Error    OCR proves text is cut at the control edge");
        Console.WriteLine();
        return 0;
    }

    /// <summary>
    /// Prints the available rule profiles (strict, relaxed, a11y) and their
    /// behaviour descriptions. No files are read or written.
    /// </summary>
    static int CmdProfiles()
    {
        Console.WriteLine("wtf-desktop-ui-audit Profiles");
        Console.WriteLine("==================================\n");
        Console.WriteLine("  strict    — All layout issues are errors");
        Console.WriteLine("  relaxed   — Non-critical issues demoted to warnings");
        Console.WriteLine("  a11y      — Focus on accessibility rules only");
        Console.WriteLine("  ux        — Layout + accessibility + UX conventions (tab order, mnemonics, dialogs, fonts)");
        Console.WriteLine();
        return 0;
    }

    /// <summary>
    /// Manages visual baseline screenshots for regression testing. Supports
    /// capturing a current UI screenshot as a baseline, comparing against a
    /// stored baseline, or updating an existing baseline.
    /// </summary>
    static int CmdSnapshot(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h")
        {
            Console.WriteLine("Usage: wtf-desktop-ui-audit snapshot <action> <name> <dll>");
            Console.WriteLine();
            Console.WriteLine("Actions:");
            Console.WriteLine("  capture  — Save current UI as baseline screenshot");
            Console.WriteLine("  compare  — Compare current UI against baseline");
            Console.WriteLine("  update   — Replace existing baseline with current UI");
            Console.WriteLine();
            Console.WriteLine("Every tab page is captured too: <Name>.png plus <Name>.<page>.png per TabPage.");
            Console.WriteLine();
            Console.WriteLine("Options:");
            Console.WriteLine("  --baseline-dir <dir>   Project root; baselines saved to <dir>/.layoutguard/baselines");
            Console.WriteLine("  --tolerance <ratio>    Acceptable diff ratio (default: 0.01)");
            return 0;
        }

        var action = args[0];
        if (args.Length < 3)
        {
            Console.Error.WriteLine("Error: snapshot requires <name> and <dll> arguments");
            return 1;
        }

        var name = args[1];
        var dllPath = args[2];

        if (!File.Exists(dllPath))
        {
            Console.Error.WriteLine($"Error: DLL not found: {dllPath}");
            return 1;
        }

        var baselineDir = default(string);
        var tolerance = 0.01;

        for (int i = 3; i < args.Length; i++)
        {
            if (args[i] == "--baseline-dir" && i + 1 < args.Length)
                baselineDir = args[++i];
            else if (args[i] == "--tolerance" && i + 1 < args.Length)
                tolerance = double.Parse(args[++i]);
        }

        var targetPath = Path.GetFullPath(dllPath);
        var loadContext = new TargetLoadContext(Path.GetDirectoryName(targetPath)!);
        var assembly = loadContext.LoadFromAssemblyPath(targetPath);
        var forms = assembly.GetTypes().Where(t =>
            typeof(Form).IsAssignableFrom(t) && !t.IsAbstract).ToList();

        if (!forms.Any())
        {
            Console.Error.WriteLine("Error: No Form types found in assembly");
            return 1;
        }

        // exact name first; a plain Contains scan let "A11yGoodForm" win over "GoodForm"
        var formType = forms.FirstOrDefault(f => f.Name == name)
            ?? forms.FirstOrDefault(f => f.Name.Contains(name))
            ?? forms.First();

        return RunSnapshotAction(action, formType, baselineDir, tolerance, dllPath);
    }

    /// <summary>
    /// Executes the concrete snapshot action (capture / compare / update)
    /// for a single Form type. Renders the form to a bitmap, then delegates
    /// to <see cref="SnapshotTester"/> for storage and diff comparison.
    /// </summary>
    static int RunSnapshotAction(string action, Type formType, string? baselineDir, double tolerance, string dllPath)
    {
        if (action is not ("capture" or "compare" or "update"))
        {
            Console.Error.WriteLine($"Error: Unknown snapshot action '{action}'. Use capture, compare, or update.");
            return 1;
        }

        var formName = formType.Name;
        Console.WriteLine($"Snapshot: {action} for {formName} from {dllPath}");

        try
            {
                var form = (Form)Activator.CreateInstance(formType)!;
                form.CreateControl();
                Thread.Sleep(200);
                Application.DoEvents();

                // effectiveDir is the project root (cwd); SnapshotTester nests ".layoutguard/baselines" itself
                var effectiveDir = baselineDir ?? Directory.GetCurrentDirectory();

                // Every state the checker sees: initial view plus each tab page (the same
                // sweep as LayoutChecker.SweepTabUnits). Baselines: <Form>.png + <Form>.<page>.png.
                var shots = new List<(string Name, Action Before)>
                {
                    (formName, () => { }),
                };
                foreach (var (suffix, page) in CollectTabPages(form))
                {
                    var tabControl = (TabControl)page.Parent!;
                    shots.Add(($"{formName}.{suffix}", () =>
                    {
                        tabControl.SelectedTab = page;
                        Thread.Sleep(30);
                        Application.DoEvents();
                    }));
                }

                int exit = 0;
                foreach (var (name, before) in shots)
                {
                    before();
                    // CaptureForm shows the form briefly — DrawToBitmap on an un-shown form
                    // renders blank, which made old snapshot baselines useless.
                    var screenshot = ScreenshotCapture.CaptureForm(form);
                    var baselinePath = SnapshotTester.GetBaselinePath(name, effectiveDir);

                    if (action == "capture")
                    {
                        SnapshotTester.CaptureBaseline(screenshot, name, effectiveDir);
                        Console.WriteLine($"Baseline captured: {baselinePath}");
                    }
                    else if (action == "compare")
                    {
                        if (!File.Exists(baselinePath))
                        {
                            Console.WriteLine($"No baseline found: {baselinePath} (run 'snapshot capture {formName}' first)");
                            exit = 1;
                            continue;
                        }

                        var baselineBytes = File.ReadAllBytes(baselinePath);
                        var report = SnapshotTester.Compare(name, baselineBytes, screenshot, tolerance);
                        Console.WriteLine($"Snapshot {name}: {(report.Passed ? "PASS" : "FAIL")}");
                        if (!report.Passed)
                        {
                            Console.WriteLine($"  {report.MismatchReason}");
                            if (report.DiffPath != null && File.Exists(report.DiffPath))
                                Console.WriteLine($"  Diff saved: {report.DiffPath}");
                            exit = 1;
                        }
                    }
                    else // update
                    {
                        SnapshotTester.CaptureBaseline(screenshot, name, effectiveDir);
                        Console.WriteLine($"Baseline updated: {baselinePath}");
                    }
                }

                form.Dispose();
                return exit;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Error: {ex.Message}");
                return 1;
            }
        }

    /// <summary>All TabPages under a control (any nesting): (name suffix, page). Suffix is the
    /// page's Name, or "tabN" by index when unnamed — matching the per-unit tags of the checker.</summary>
    static List<(string Suffix, TabPage Page)> CollectTabPages(Control parent)
    {
        var pages = new List<(string, TabPage)>();
        foreach (Control c in parent.Controls)
        {
            if (c is TabControl tc)
            {
                for (int i = 0; i < tc.TabPages.Count; i++)
                {
                    var page = tc.TabPages[i];
                    pages.Add((string.IsNullOrWhiteSpace(page.Name) ? $"tab{i}" : page.Name, page));
                    pages.AddRange(CollectTabPages(page));
                }
            }
            else
            {
                pages.AddRange(CollectTabPages(c));
            }
        }
        return pages;
    }

    /// <summary>
    /// Prints system diagnostics: tool version, .NET framework, OS info,
    /// DPI settings, config-file status, and baseline-directory status.
    /// Used for debugging and support tickets.
    /// </summary>
    internal static int CmdDoctor()
    {
        Console.WriteLine("wtf-desktop-ui-audit — Doctor");
        Console.WriteLine("===================================\n");
        var version = typeof(LayoutChecker).Assembly.GetName().Version;
        Console.WriteLine($"Version: {version}");
        Console.WriteLine($"Framework: .NET 8");
        Console.WriteLine($"OS: {Environment.OSVersion}");
        Console.WriteLine($"DPI: {Graphics.FromHwnd(IntPtr.Zero).DpiX}x{Graphics.FromHwnd(IntPtr.Zero).DpiY}");
        Console.WriteLine();

        var configPath = Path.Combine(Directory.GetCurrentDirectory(), ".layoutguard.json");
        Console.WriteLine($"Config: {(File.Exists(configPath) ? "Found" : "Not found")}");

        var baselineDir = Path.Combine(Directory.GetCurrentDirectory(), ".layoutguard", "baselines");
        Console.WriteLine($"Baselines: {(Directory.Exists(baselineDir) ? $"Found ({Directory.GetFiles(baselineDir, "*.png").Length} files)" : "Not found")}");
        Console.WriteLine();
        Console.WriteLine("Diagnosis: OK");
        return 0;
    }

    /// <summary>
    /// Prints the URL of the JSON schema used for <c>.layoutguard.json</c>
    /// configuration files. No network request is made.
    /// </summary>
    static int CmdSchema()
    {
        Console.WriteLine("https://raw.githubusercontent.com/wtfsoftware/wtf-desktop-ui-audit/main/schema.json");
        return 0;
    }

    /// <summary>
    /// Compares two JSON check reports (produced with <c>check --format json --output</c>)
    /// and prints added/removed issues. Exit code 1 when issues were added.
    /// </summary>
    internal static int CmdDiff(string[] args)
    {
        if (args.Length > 0 && args[0] is "--help" or "-h")
        {
            Console.WriteLine("Usage: wtf-desktop-ui-audit diff <before> <after> | diff --against <baseline> <current>");
            Console.WriteLine("       Inputs may be JSON (check --format json) or SARIF (check --format sarif).");
            Console.WriteLine("       --json  machine-readable summary {added,removed,unchanged,addedIssues}.");
            Console.WriteLine("       Exit code is 1 when issues were added.");
            return 0;
        }

        // --against <file> is an alias for the before-position (PLAN.md CI example).
        var json = args.Contains("--json");
        var paths = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--against" && i + 1 < args.Length) paths.Insert(0, args[++i]);
            else if (!args[i].StartsWith("-")) paths.Add(args[i]);
        }
        if (paths.Count < 2)
        {
            Console.Error.WriteLine("Error: two report paths required. See: wtf-desktop-ui-audit diff --help");
            return 1;
        }
        foreach (var path in paths.Take(2))
        {
            if (!File.Exists(path))
            {
                Console.Error.WriteLine($"Error: report not found: {path}");
                return 1;
            }
        }

        LayoutReport before, after;
        try
        {
            before = LoadReport(paths[0]);
            after = LoadReport(paths[1]);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error parsing reports: {ex.Message}");
            return 1;
        }

        var (added, removed, unchangedCount) = ReportDiff.Compare(before, after);

        // Machine-readable summary for CI consumers (the wtf-desktop-ui-audit GitHub Action posts
        // this as a PR comment); human text stays the default.
        if (json)
        {
            var summary = new
            {
                added = added.Count,
                removed = removed.Count,
                unchanged = unchangedCount,
                addedIssues = added.Select(i => new
                {
                    ruleId = i.RuleId,
                    ruleName = i.RuleName,
                    control = i.ControlName,
                    severity = i.Severity.ToString(),
                    detail = i.Detail
                }).ToList(),
                removedIssues = removed.Select(i => new { ruleId = i.RuleId, control = i.ControlName }).ToList()
            };
            Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(summary));
            return added.Count > 0 ? 1 : 0;
        }

        Console.WriteLine($"Diff {paths[0]} -> {paths[1]}: +{added.Count} added, -{removed.Count} removed, {unchangedCount} unchanged");
        foreach (var issue in added)
            Console.WriteLine($"  + [{issue.RuleId}] {issue.RuleName} @ {issue.ControlName}: {issue.Detail}");
        foreach (var issue in removed)
            Console.WriteLine($"  - [{issue.RuleId}] {issue.RuleName} @ {issue.ControlName}: {issue.Detail}");

        return added.Count > 0 ? 1 : 0;
    }

    /// <summary>Parses a comma-separated list with element validation; false if any element is invalid.</summary>
    private static bool TryParseList<T>(string spec, Func<string, T> parse, out List<T> values)
    {
        values = new List<T>();
        foreach (var part in spec.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var v = parse(part);
            if (v == null || v.Equals(-1) || v.Equals(-1f)) return false;
            values.Add(v);
        }
        return values.Count > 0;
    }

    /// <summary>
    /// Writes one PNG per render variant of a form into the <c>--screenshot</c> dir.
    /// Runs on a dedicated STA thread with fresh instances: <c>LayoutChecker.Check</c>
    /// disposes the form it checks, and <see cref="RenderOptions"/> must be applied before
    /// the capture. Multimodal agents read these PNGs directly — geometry rules being
    /// silent does not mean the form looks right. A failed screenshot never fails the check.
    /// </summary>
    static void TryCaptureFormScreenshots(Type formType, bool hasParameterlessCtor, MethodInfo? factory,
        List<RenderOptions?> variants, bool matrixOn, string dir)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                Directory.CreateDirectory(dir);
                foreach (var variant in variants)
                {
                    var form = hasParameterlessCtor
                        ? (Form)Activator.CreateInstance(formType)!
                        : (Form)factory!.Invoke(null, null)!;
                    try
                    {
                        variant?.ApplyTo(form);
                        form.Show();
                        Application.DoEvents();
                        var tag = matrixOn ? "@" + variant!.ContextLabel : "";
                        File.WriteAllBytes(Path.Combine(dir, formType.Name + tag + ".png"),
                            ScreenshotCapture.CaptureForm(form));
                    }
                    finally
                    {
                        form.Dispose();
                    }
                }
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error != null)
            Console.Error.WriteLine($"Screenshot failed for {formType.Name}: {error.Message}");
    }

    /// <summary>
    /// Maps git diff paths to Form type names: <c>src/Foo.Designer.cs</c> and <c>src/Foo.cs</c>
    /// map to <c>Foo</c>. Public for tests; no source↔type map (see TryGitChangedFormNames).
    /// </summary>
    internal static IEnumerable<string> ToFormNames(IEnumerable<string> paths) =>
        paths
            .Where(p => p.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            .Select(Path.GetFileNameWithoutExtension)
            .Select(n => n.EndsWith(".Designer", StringComparison.OrdinalIgnoreCase) ? n[..^9] : n)
            .Where(n => !string.IsNullOrEmpty(n));

    /// <summary>
    /// Form names for <c>--changed</c> from <c>git diff --name-only HEAD</c> in the CWD.
    /// shortcut: tracked changes only — brand-new form files are not in the diff yet, pass
    /// them with --form or run unscoped; upgrade if staged-file support is ever requested.
    /// </summary>
    static bool TryGitChangedFormNames(out List<string> names)
    {
        names = new List<string>();
        try
        {
            var psi = new ProcessStartInfo("git", "diff --name-only HEAD")
            {
                WorkingDirectory = Directory.GetCurrentDirectory(),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            using var process = Process.Start(psi);
            var stdout = process.StandardOutput.ReadToEnd();
            process.WaitForExit();
            if (process.ExitCode != 0)
            {
                Console.Error.WriteLine($"Error: --changed needs a git repository (git diff exited with {process.ExitCode})");
                return false;
            }
            names = ToFormNames(stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return true;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Error: --changed could not run git: {ex.Message}");
            return false;
        }
    }

    // A JSON object with a top-level "runs" array is SARIF; anything else is our own report format.
    private static LayoutReport LoadReport(string path)

    {
        var text = File.ReadAllText(path);
        using var probe = System.Text.Json.JsonDocument.Parse(text);
        return probe.RootElement.ValueKind == System.Text.Json.JsonValueKind.Object
               && probe.RootElement.TryGetProperty("runs", out _)
            ? SarifReporter.Parse(text)
            : JsonReporter.Parse(text);
    }

    /// <summary>
    /// Prints the recent check-run history recorded by <c>check</c> into
    /// <c>.layoutguard/metrics.json</c> (next to the config or in the current directory).
    /// </summary>
    static int CmdTrend(string[] args)
    {
        if (args.Length > 0 && args[0] is "--help" or "-h")
        {
            Console.WriteLine("Usage: wtf-desktop-ui-audit trend [--runs <N>]");
            return 0;
        }

        var runs = 5;
        for (int i = 0; i < args.Length; i++)
            if (args[i] == "--runs" && i + 1 < args.Length && int.TryParse(args[++i], out var n)) runs = n;

        TrendReporter.ShowTrend(runs);
        return 0;
    }

    /// <summary>
    /// Checks a WPF XAML file for layout issues. The XAML is parsed and checked
    /// headlessly on an STA thread (WPF thread affinity).
    /// </summary>
    internal static int CmdCheckWpf(string[] args)
    {
        if (args.Length == 0 || args[0] is "--help" or "-h")
        {
            Console.WriteLine("Usage: wtf-desktop-ui-audit check-wpf <xaml-file> [--format <console|summary|json|sarif>] [--exclude-rules <ids>] [--no-tab-expansion] [--output <path>]");
            Console.WriteLine("  --no-tab-expansion  Check only the active tab; do not switch TabItems");
            Console.WriteLine("                      (their SelectionChanged handlers run during a normal check)");
            Console.WriteLine("  x:Class and event-handler attributes are stripped automatically (parsed without code-behind).");
            return 0;
        }

        var xamlPath = args[0];
        if (!File.Exists(xamlPath))
        {
            Console.Error.WriteLine($"Error: XAML file not found: {xamlPath}");
            return 1;
        }

        var format = "console";
        var output = default(string);
        var excludeRules = default(string);
        var expandTabs = true;
        for (int i = 1; i < args.Length; i++)
        {
            if (args[i] == "--format" && i + 1 < args.Length) format = args[++i];
            else if (args[i] == "--output" && i + 1 < args.Length) output = args[++i];
            else if (args[i] == "--exclude-rules" && i + 1 < args.Length) excludeRules = args[++i];
            else if (args[i] == "--no-tab-expansion") expandTabs = false;
        }

        var xaml = File.ReadAllText(xamlPath);
        LayoutReport? report = null;
        Exception? error = null;

        // XAML parsing and the layout check need an STA thread; the check runs on
        // the thread that created the tree (WpfInspector uses the owning dispatcher).
        var thread = new Thread(() =>
        {
            try
            {
                var root = WpfInspector.ParseXaml(xaml, new Uri(xamlPath, UriKind.Absolute));
                if (root is System.Windows.Window window)
                    report = WpfInspector.CheckWindow(window, startupDelayMs: 50, expandTabs: expandTabs);
                else if (root is System.Windows.FrameworkElement element)
                    report = WpfInspector.CheckUserControl(
                        new System.Windows.Controls.ContentControl { Content = element }, startupDelayMs: 50, expandTabs: expandTabs);
                else
                    error = new InvalidOperationException("XAML root must be a Window or a framework element");
            }
            catch (Exception ex)
            {
                error = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (error != null)
        {
            Console.Error.WriteLine($"Error: {error.Message}");
            return 1;
        }

        // WpfInspector builds its own registry, so exclusion here is a report-level
        // filter (the WPF rule set is small; shortcut: upgrade if the suite grows).
        if (excludeRules is not null)
        {
            var filter = new RuleFilter(null, excludeRules);
            report = new LayoutReport(report!.Issues.Where(i => filter.IsIncluded(i.RuleId)).ToList(), report!.Controls);
        }

        var (wpfReport, wpfSuppressed) = ApplySuppressions(report!, LoadSuppressions(), formName: null);
        report = wpfReport;

        switch (format)
        {
            case "summary":
            {
                var summary = SummaryReporter.Serialize(report!);
                if (output != null) File.WriteAllText(output, summary);
                else Console.Write(summary);
                break;
            }
            case "json":
                if (output != null) JsonReporter.Save(report!, output);
                else Console.WriteLine(JsonReporter.Serialize(report!));
                break;
            case "sarif":
                SarifReporter.Save(report!, output ?? Path.ChangeExtension(xamlPath, ".sarif"));
                Console.WriteLine($"SARIF report saved: {output ?? Path.ChangeExtension(xamlPath, ".sarif")}");
                break;
            default:
                ConsoleReporter.Report(report!);
                break;
        }

        if (wpfSuppressed > 0 && format != "json")
            Console.WriteLine($"suppressed: {wpfSuppressed} issue(s) by \"suppress\" in .layoutguard.json");

        return report!.ErrorCount > 0 ? 1 : 0;
    }

    /// <summary>
    /// Merges multiple <see cref="LayoutReport"/> instances into a single
    /// report by concatenating their <see cref="LayoutIssue"/> and
    /// <see cref="ControlRect"/> collections.
    /// </summary>
    static LayoutReport MergeReports(List<LayoutReport> reports)
    {
        var allIssues = new List<LayoutIssue>();
        var allControls = new List<ControlRect>();
        foreach (var report in reports)
        {
            allIssues.AddRange(report.Issues);
            allControls.AddRange(report.Controls);
        }
        return new LayoutReport(allIssues, allControls);
    }
}
