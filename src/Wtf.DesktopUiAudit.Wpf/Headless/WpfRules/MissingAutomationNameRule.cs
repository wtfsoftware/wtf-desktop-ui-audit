using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Headless.WpfRules;

/// <summary>
/// WPF005: MissingAutomationName — an interactive control that exposes no name through
/// the WPF UIA fallback chain: AutomationProperties.Name, string Content, or a ToolTip
/// (the walker maps ToolTip to AccessibleDescription). Icon-only buttons are the classic
/// case: screen readers announce them as just "button".
///
/// Narrower than the shared A11y002: that rule uses WinForms skip-lists and does not
/// accept ToolTip/HelpText as a naming source, so it false-positives on WPF tooltips.
/// </summary>
public class MissingAutomationNameRule : IRule
{
    public string RuleId => "WPF005";
    public string RuleName => "MissingAutomationName";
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
            if (!WpfInteractiveTypes.IsInteractive(c.Type))
                continue;
            if (!string.IsNullOrEmpty(c.AccessibleName))
                continue;
            if (!string.IsNullOrEmpty(c.AccessibleDescription))
                continue;

            issues.Add(LayoutIssue.Create(
                ruleId: "WPF005",
                ruleName: "MissingAutomationName",
                severity: Severity.Warning,
                controlName: c.Name,
                controlType: c.Type,
                detail: $"{c.Name} ({c.Type}) has no AutomationProperties.Name, no text content and no ToolTip — screen readers announce it by type only. Set AutomationProperties.Name or add a labeling TextBlock with AutomationProperties.LabeledBy."));
        }

        return issues;
    }
}
