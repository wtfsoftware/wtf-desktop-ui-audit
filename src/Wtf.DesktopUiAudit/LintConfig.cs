using System.Text.Json;
using System.Text.Json.Serialization;
using Wtf.DesktopUiAudit.Headless.Rules;
using Wtf.DesktopUiAudit.Rules;
using Wtf.DesktopUiAudit.VisualAnalysis;

namespace Wtf.DesktopUiAudit;

/// <summary>
/// Root configuration model for .layoutguard.json
/// </summary>
public sealed class LintConfig
{
    public string? Version { get; set; } = "2.0";

    [JsonPropertyName("rules")]
    public Dictionary<string, string>? RuleSeverities { get; set; } = new();

    [JsonPropertyName("headless")]
    public HeadlessConfig? Headless { get; set; } = new();

    [JsonPropertyName("ignores")]
    public IgnoreConfig? Ignores { get; set; } = new();

    [JsonPropertyName("reporting")]
    public ReportingConfig? Reporting { get; set; } = new();

    [JsonPropertyName("autofix")]
    public AutofixConfig? Autofix { get; set; } = new();

    [JsonPropertyName("profiles")]
    public Dictionary<string, ProfileConfig>? Profiles { get; set; } = new();

    [JsonPropertyName("visual")]
    public VisualAnalysisConfig? Visual { get; set; }

    /// <summary>Per-run issue suppressions: rule × optional form × optional control.</summary>
    [JsonPropertyName("suppress")]
    public List<SuppressionEntry>? Suppressions { get; set; }

    /// <summary>
    /// Path to the issues baseline JSON. When set, <c>wtf-desktop-ui-audit check</c> gates on issues
    /// ADDED versus this report (jest pattern) instead of the absolute issue count.
    /// </summary>
    [JsonPropertyName("baseline")]
    public string? Baseline { get; set; }

    /// <summary>
    /// Load configuration from a JSON file.
    /// </summary>
    public static LintConfig Load(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Configuration file not found: {filePath}", filePath);
        var json = File.ReadAllText(filePath);
        return Serialize(json);
    }

    /// <summary>
    /// Serialize JSON string to LintConfig.
    /// </summary>
    public static LintConfig Serialize(string json)
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
        };
        return JsonSerializer.Deserialize<LintConfig>(json, options) ?? new LintConfig();
    }

    /// <summary>
    /// Save configuration to a JSON file.
    /// </summary>
    public void Save(string filePath)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        var json = JsonSerializer.Serialize(this, options);
        File.WriteAllText(filePath, json);
    }

    /// <summary>
    /// Discover a .layoutguard.json config file starting from the given path
    /// and walking up the directory tree.
    /// </summary>
    public static string? Discover(string basePath)
    {
        var dir = new DirectoryInfo(basePath);
        while (dir != null)
        {
            var configPath = Path.Combine(dir.FullName, ".layoutguard.json");
            if (File.Exists(configPath))
                return configPath;
            dir = dir.Parent;
        }
        return null;
    }
}

/// <summary>
/// Headless configuration settings.
/// </summary>
public sealed class HeadlessConfig
{
    /// <summary>Minimum form coverage percent for L003 NoGaps (80 = the rule's historical 0.80 ratio).</summary>
    [JsonPropertyName("gapThreshold")]
    public int GapThreshold { get; set; } = (int)(NoGapsRule.DefaultMinCoverageRatio * 100);

    [JsonPropertyName("startupDelayMs")]
    public int StartupDelayMs { get; set; } = 200;

    [JsonPropertyName("timeoutSeconds")]
    public int TimeoutSeconds { get; set; } = 30;

    [JsonPropertyName("controls")]
    public ControlsConfig? Controls { get; set; } = new();

    [JsonPropertyName("accessibility")]
    public AccessibilityConfig? Accessibility { get; set; } = new();

    [JsonPropertyName("screenshot")]
    public ScreenshotConfig? Screenshot { get; set; } = new();
}

/// <summary>
/// Control-specific configuration.
/// </summary>
public sealed class ControlsConfig
{
    [JsonPropertyName("maxControlCount")]
    public int MaxControlCount { get; set; } = 100;

    [JsonPropertyName("maxDepth")]
    public int MaxDepth { get; set; } = DeepNestingRule.DefaultMaxDepth;
}

/// <summary>
/// Accessibility-specific configuration.
/// </summary>
public sealed class AccessibilityConfig
{
    [JsonPropertyName("contrastRatioAA")]
    public float ContrastRatioAA { get; set; } = 4.5f;

    [JsonPropertyName("contrastRatioAAA")]
    public float ContrastRatioAAA { get; set; } = 7.0f;

    [JsonPropertyName("minFontSizePt")]
    public int MinFontSizePt { get; set; } = 9;

    [JsonPropertyName("minTouchTargetPx")]
    public int MinTouchTargetPx { get; set; } = 24;
}

/// <summary>
/// Screenshot configuration.
/// </summary>
public sealed class ScreenshotConfig
{
    [JsonPropertyName("baselineDir")]
    public string? BaselineDir { get; set; } = ".layoutguard/baselines";

    [JsonPropertyName("defaultTolerance")]
    public double DefaultTolerance { get; set; } = 0.01;

    [JsonPropertyName("captureOnFail")]
    public bool CaptureOnFail { get; set; } = true;
}

/// <summary>
/// Ignore patterns configuration.
/// </summary>
public sealed class IgnoreConfig
{
    [JsonPropertyName("controlNames")]
    public List<string>? ControlNames { get; set; } = new();

    [JsonPropertyName("controlTypes")]
    public List<string>? ControlTypes { get; set; } = new();

    [JsonPropertyName("rulePatterns")]
    public List<string>? RulePatterns { get; set; } = new();

    [JsonPropertyName("filePatterns")]
    public List<string>? FilePatterns { get; set; } = new();

    /// <summary>
    /// Check if a control should be ignored.
    /// </summary>
    public bool ShouldIgnore(string controlName, string controlType)
    {
        if (ControlNames?.Any(n => controlName.Equals(n, StringComparison.OrdinalIgnoreCase)) == true)
            return true;

        if (ControlTypes?.Any(t => controlType.Equals(t, StringComparison.OrdinalIgnoreCase)) == true)
            return true;

        return false;
    }
}

/// <summary>
/// Reporting configuration.
/// </summary>
public sealed class ReportingConfig
{
    [JsonPropertyName("format")]
    public string? Format { get; set; } = "console";

    [JsonPropertyName("outputFile")]
    public string? OutputFile { get; set; } = "layout-report.json";

    [JsonPropertyName("sarif")]
    public SarifReportingConfig? Sarif { get; set; } = new();

    [JsonPropertyName("junit")]
    public JUnitReportingConfig? JUnit { get; set; } = new();

    [JsonPropertyName("githubActions")]
    public GitHubActionsReportingConfig? GitHubActions { get; set; } = new();
}

/// <summary>
/// SARIF reporting configuration.
/// </summary>
public sealed class SarifReportingConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("outputFile")]
    public string? OutputFile { get; set; } = "layout-report.sarif";
}

/// <summary>
/// JUnit reporting configuration.
/// </summary>
public sealed class JUnitReportingConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("outputFile")]
    public string? OutputFile { get; set; } = "test-results.xml";
}

/// <summary>
/// GitHub Actions reporting configuration.
/// </summary>
public sealed class GitHubActionsReportingConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("annotationMode")]
    public string? AnnotationMode { get; set; } = "warning";
}

/// <summary>
/// Autofix configuration.
/// </summary>
public sealed class AutofixConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("includeRules")]
    public List<string>? IncludeRules { get; set; } = new();

    [JsonPropertyName("dryRun")]
    public bool DryRun { get; set; } = false;
}

/// <summary>
/// Profile configuration.
/// </summary>
public sealed class ProfileConfig
{
    [JsonPropertyName("severityOverride")]
    public string? SeverityOverride { get; set; }

    [JsonPropertyName("includeRules")]
    public List<string>? IncludeRules { get; set; }

    [JsonPropertyName("excludeRules")]
    public List<string>? ExcludeRules { get; set; }
}

/// <summary>
/// A suppression entry: hides issues whose rule id matches (globs allowed, same
/// semantics as --exclude-rules), optionally narrowed to a Form type name and/or a
/// control name. "why" is documentation for humans and is not matched.
/// </summary>
public sealed class SuppressionEntry
{
    [JsonPropertyName("rule")]
    public string Rule { get; set; } = "";

    [JsonPropertyName("form")]
    public string? Form { get; set; }

    [JsonPropertyName("control")]
    public string? Control { get; set; }

    [JsonPropertyName("why")]
    public string? Why { get; set; }

    public bool Matches(LayoutIssue issue, string? formName) =>
        RuleMatches(issue.RuleId)
        && (Form is null || formName?.Equals(Form, StringComparison.OrdinalIgnoreCase) == true)
        && (Control is null || issue.ControlName?.Equals(Control, StringComparison.OrdinalIgnoreCase) == true);

    private bool RuleMatches(string ruleId) =>
        string.IsNullOrEmpty(Rule) || !new Rules.RuleFilter(null, Rule).IsIncluded(ruleId);
}
