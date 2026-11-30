using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// UX003: InteractiveTabStopOff — a visible, enabled input control excluded
/// from the tab chain (TabStop=false) cannot be reached by keyboard users.
/// PictureBox/ProgressBar are exempt: their default TabStop=false is correct.
/// </summary>
public class InteractiveTabStopOffRule : IRule
{
    public string RuleId => "UX003";
    public string RuleName => "InteractiveTabStopOff";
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

        foreach (var c in controls)
        {
            if (!UxTypes.ShouldTab(c.Type) || !c.Visible || !c.Enabled || c.TabStop)
                continue;

            issues.Add(LayoutIssue.Create(
                ruleId: "UX003",
                ruleName: "InteractiveTabStopOff",
                severity: Severity.Warning,
                controlName: c.Name,
                controlType: c.Type,
                detail: $"{c.Name} ({c.Type}) is visible and enabled but TabStop=false — keyboard users cannot focus it.",
                fixSuggestion: "Set TabStop = true, or hide the control if keyboard access is not intended."));
        }

        return issues;
    }
}
