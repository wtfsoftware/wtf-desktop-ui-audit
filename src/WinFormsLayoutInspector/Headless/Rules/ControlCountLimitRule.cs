using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// PERF001: ControlCountLimit — Forms should not have excessive controls.
/// </summary>
public class ControlCountLimitRule : IRule
{
    private const int MaxControls = 100;

    public string RuleId => "PERF001";
    public string RuleName => "ControlCountLimit";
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

        if (controls.Count > MaxControls)
        {
            issues.Add(LayoutIssue.Create(
                ruleId: "PERF001",
                ruleName: "ControlCountLimit",
                severity: Severity.Warning,
                controlName: "form",
                controlType: "Form",
                detail: $"Form has {controls.Count} controls (limit: {MaxControls}). Consider using virtualization or splitting into multiple forms."));
        }

        return issues;
    }
}
