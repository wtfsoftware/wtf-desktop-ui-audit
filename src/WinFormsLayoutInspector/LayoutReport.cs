namespace WinFormsLayoutInspector;

/// <summary>
/// Result of a layout check. Contains all issues found and all control snapshots.
/// AssertPass() throws if there are any Error or Warning issues.
/// </summary>
public sealed class LayoutReport
{
    public IReadOnlyList<LayoutIssue> Issues { get; }
    public IReadOnlyList<ControlRect> Controls { get; }

    public int TotalCount => Issues.Count;
    public int ErrorCount => Issues.Count(i => i.Severity == Severity.Error);
    public int WarningCount => Issues.Count(i => i.Severity == Severity.Warning);
    public int InfoCount => Issues.Count(i => i.Severity == Severity.Info);

    public bool HasErrors => ErrorCount > 0;
    public bool HasWarnings => WarningCount > 0;

    /// <summary>
    /// True if no Error and no Warning issues were found.
    /// Info issues do not affect pass status.
    /// </summary>
    public bool IsPass => !HasErrors && !HasWarnings;

    public LayoutReport(IEnumerable<LayoutIssue> issues, IReadOnlyList<ControlRect> controls)
    {
        Issues = issues.ToList().AsReadOnly();
        Controls = controls;
    }

    /// <summary>
    /// Throws LayoutAssertException if there are any Error or Warning issues.
    /// The exception message lists all failing issues.
    /// </summary>
    public void AssertPass()
    {
        var failing = Issues.Where(i => i.Severity == Severity.Error || i.Severity == Severity.Warning).ToList();
        if (failing.Count == 0)
            return;

        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"Layout check failed: {failing.Count} issue(s) found.");
        sb.AppendLine();

        foreach (var group in failing.GroupBy(i => i.Severity))
        {
            var label = group.Key == Severity.Error ? "ERROR" : "WARNING";
            sb.AppendLine($"--- {label} ---");
            foreach (var issue in group)
            {
                sb.Append($"  [{issue.RuleId}] {issue.RuleName}");
                if (!string.IsNullOrEmpty(issue.FilePath))
                    sb.Append($" ({issue.FilePath}:{issue.Line})");
                if (!string.IsNullOrEmpty(issue.ControlName))
                    sb.Append($" @{issue.ControlName}");
                sb.AppendLine();
                sb.AppendLine($"    {issue.Detail}");
                if (!string.IsNullOrEmpty(issue.FixSuggestion))
                    sb.AppendLine($"    FIX: {issue.FixSuggestion}");
                sb.AppendLine();
            }
        }

        throw new LayoutAssertException(sb.ToString(), failing);
    }
}

/// <summary>
/// Exception thrown by LayoutReport.AssertPass() when issues are found.
/// </summary>
public sealed class LayoutAssertException : Exception
{
    public IReadOnlyList<LayoutIssue> Issues { get; }

    public LayoutAssertException(string message, IReadOnlyList<LayoutIssue> issues)
        : base(message)
    {
        Issues = issues;
    }
}
