namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// Predefined rule profiles for common testing scenarios.
/// Profiles control which rules are registered and their default severity.
/// </summary>
public enum RuleProfile
{
    /// <summary>
    /// All rules enabled as errors. Fails on any issue.
    /// Best for CI/CD pipelines where you want strict quality gates.
    /// </summary>
    Strict,

    /// <summary>
    /// All rules enabled. Error and Warning as-is; Info promoted to Warning.
    /// Best for local development where you want visibility without blocking.
    /// </summary>
    Relaxed,

    /// <summary>
    /// Layout rules + accessibility rules. All as warnings (except Error-level).
    /// Best for accessibility audits (WCAG compliance).
    /// </summary>
    Accessibility,

    /// <summary>
    /// Layout rules + performance rules.
    /// Best for performance profiling of UI layouts.
    /// </summary>
    Performance,

    /// <summary>
    /// Layout rules only, severity as defined by each rule.
    /// Default profile — suitable for general-purpose use.
    /// </summary>
    LayoutOnly,

    /// <summary>
    /// Layout + accessibility + UX convention rules (tab order, mnemonics,
    /// dialog buttons, fonts). Best for usability audits of dialogs and forms.
    /// </summary>
    Ux,
}
