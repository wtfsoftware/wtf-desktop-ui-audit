using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// PERF005: HiddenControlWaste — Hidden controls (Visible=false) that are still part of the control tree.
/// </summary>
public class HiddenControlWasteRule : IRule
{
    public string RuleId => "PERF005";
    public string RuleName => "HiddenControlWaste";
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

        var hidden = controls.Where(c => !c.Visible && c.Bounds.Width > 0 && c.Bounds.Height > 0).ToList();

        foreach (var c in hidden)
        {
            issues.Add(LayoutIssue.Create(
                ruleId: "PERF005",
                ruleName: "HiddenControlWaste",
                severity: Severity.Info,
                controlName: c.Name,
                controlType: c.Type,
                detail: $"{c.Name} ({c.Type}) is hidden (Visible=false) but still consumes layout space and is part of the control tree. Consider removing it entirely or using Bounds=Rectangle.Empty."));
        }

        return issues;
    }
}
