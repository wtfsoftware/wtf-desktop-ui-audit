using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// PERF003: DeepNestingWarning — Excessive control nesting degrades performance.
/// </summary>
public class DeepNestingRule : IRule
{
    private const int MaxDepth = 8;

    public string RuleId => "PERF003";
    public string RuleName => "DeepNesting";
    public Severity DefaultSeverity => Severity.Warning;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls)
    {
        var issues = new List<LayoutIssue>();

        var deepest = controls.OrderByDescending(c => c.Depth).FirstOrDefault();
        if (deepest != null && deepest.Depth > MaxDepth)
        {
            issues.Add(LayoutIssue.Create(
                ruleId: "PERF003",
                ruleName: "DeepNesting",
                severity: Severity.Warning,
                controlName: deepest.Name,
                controlType: deepest.Type,
                detail: $"{deepest.Name} is nested {deepest.Depth} levels deep (limit: {MaxDepth}). Deep nesting degrades layout performance and maintainability."));
        }

        return issues;
    }
}
