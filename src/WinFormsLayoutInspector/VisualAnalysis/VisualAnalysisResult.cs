namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// Result of heuristic visual analysis.
/// Contains detected visual issues from all heuristic rules.
/// </summary>
public sealed class VisualAnalysisResult
{
    public List<VisualIssue> Issues { get; } = new();

    public int TotalCount => Issues.Count;
    public int ErrorCount => Issues.Count(i => i.Severity == Severity.Error);
    public int WarningCount => Issues.Count(i => i.Severity == Severity.Warning);
    public int InfoCount => Issues.Count(i => i.Severity == Severity.Info);

    public bool HasIssues => TotalCount > 0;
    public bool HasErrors => ErrorCount > 0;

    public void Add(VisualIssue issue)
    {
        if (issue != null)
            Issues.Add(issue);
    }

    public void AddRange(IEnumerable<VisualIssue> issues)
    {
        if (issues == null) return;
        Issues.AddRange(issues);
    }

    public Dictionary<string, object?> ToSummary()
    {
        return new Dictionary<string, object?>
        {
            { "total", TotalCount },
            { "errors", ErrorCount },
            { "warnings", WarningCount },
            { "info", InfoCount },
            { "ruleBreakdown", Issues.GroupBy(i => i.RuleId)
                .ToDictionary(g => g.Key, g => (object)g.Count()) }
        };
    }
}
