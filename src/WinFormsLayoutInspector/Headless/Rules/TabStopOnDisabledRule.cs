using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// A11y009: TabStopOnDisabled — Disabled controls should not have TabStop enabled.
/// </summary>
public class TabStopOnDisabledRule : IRule
{
    public string RuleId => "A11y009";
    public string RuleName => "TabStopOnDisabled";
    public Severity DefaultSeverity => Severity.Info;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls)
    {
        var issues = new List<LayoutIssue>();

        foreach (var c in controls)
        {
            if (!c.Enabled && c.TabStop)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "A11y009",
                    ruleName: "TabStopOnDisabled",
                    severity: Severity.Info,
                    controlName: c.Name,
                    controlType: c.Type,
                    detail: $"{c.Name} ({c.Type}) is disabled but still has TabStop enabled. Disabled controls should not receive keyboard focus."));
            }
        }

        return issues;
    }
}
