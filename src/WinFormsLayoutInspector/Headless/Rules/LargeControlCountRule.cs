using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// PERF004: LargeControlCount — Forms with >50 controls of the same type.
/// </summary>
public class LargeControlCountRule : IRule
{
    private const int MaxSameType = 50;

    public string RuleId => "PERF004";
    public string RuleName => "LargeControlCount";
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

        var byType = controls.GroupBy(c => c.Type);
        foreach (var group in byType)
        {
            if (group.Count() > MaxSameType)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "PERF004",
                    ruleName: "LargeControlCount",
                    severity: Severity.Warning,
                    controlType: group.Key,
                    detail: $"Form has {group.Count()} controls of type '{group.Key}' (limit: {MaxSameType}). Consider virtualization (DataGridView, ListBox)."));
            }
        }

        return issues;
    }
}
