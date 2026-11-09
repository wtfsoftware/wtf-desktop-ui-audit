namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// All layout rules implement this interface.
/// Rules are self-contained: they receive a context and return issues.
/// </summary>
public interface IRule
{
    /// <summary>Unique identifier, e.g. "L001", "A11y001", "PERF001".</summary>
    string RuleId { get; }

    /// <summary>Human-readable name, e.g. "NoOverlaps".</summary>
    string RuleName { get; }

    /// <summary>Default severity for this rule.</summary>
    Severity DefaultSeverity { get; }

    /// <summary>Whether this rule is enabled. Set to false to exclude.</summary>
    bool IsEnabled { get; set; }

    /// <summary>Optional severity override set by RuleRegistry.SetSeverity().</summary>
    Severity? OverrideSeverity { get; set; }

    /// <summary>
    /// Check the control snapshots and return any issues found.
    /// </summary>
    /// <param name="context">Read-only context with controls, metadata, and extensions.</param>
    /// <returns>Non-empty list of issues if rule detected problems; empty list for clean pass.</returns>
    IReadOnlyList<LayoutIssue> Check(RuleContext context);
}

/// <summary>
/// Generic version of IRule for strongly-typed context (used by multi-framework support).
/// </summary>
public interface IRule<TContext> where TContext : RuleContext
{
    string RuleId { get; }
    string RuleName { get; }
    Severity DefaultSeverity { get; }
    bool IsEnabled { get; set; }
    Severity? OverrideSeverity { get; set; }

    IReadOnlyList<LayoutIssue> Check(TContext context);
}
