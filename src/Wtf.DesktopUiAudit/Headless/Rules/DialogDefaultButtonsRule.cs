using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// UX004: DialogDefaultButtons — a form offering OK/Apply/Save/Yes without
/// AcceptButton loses Enter; Cancel/Close/No without CancelButton loses Esc.
/// Silent when no formInfo (the metadata is not in older snapshots).
/// </summary>
public class DialogDefaultButtonsRule : IRule
{
    public string RuleId => "UX004";
    public string RuleName => "DialogDefaultButtons";
    public Severity DefaultSeverity => Severity.Warning;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls, context.GetExtension<FormInfo>("formInfo"));
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls, FormInfo? formInfo)
    {
        var issues = new List<LayoutIssue>();
        if (formInfo is null) return issues;

        var buttons = controls
            .Where(c => c.Type == "Button" && c.Visible && c.Enabled && !string.IsNullOrWhiteSpace(c.Text))
            .ToList();

        var accept = buttons.FirstOrDefault(c => UxTypes.IsAcceptText(c.Text));
        var cancel = buttons.FirstOrDefault(c => UxTypes.IsCancelText(c.Text));

        if (accept is not null && string.IsNullOrEmpty(formInfo.AcceptButtonName))
            issues.Add(LayoutIssue.Create(
                ruleId: "UX004",
                ruleName: "DialogDefaultButtons",
                severity: Severity.Warning,
                controlName: accept.Name,
                controlType: accept.Type,
                detail: $"'{accept.Text}' is the default action but the form's AcceptButton is not set — Enter does not activate it.",
                fixSuggestion: "Set Form.AcceptButton to this button."));

        if (cancel is not null && string.IsNullOrEmpty(formInfo.CancelButtonName))
            issues.Add(LayoutIssue.Create(
                ruleId: "UX004",
                ruleName: "DialogDefaultButtons",
                severity: Severity.Warning,
                controlName: cancel.Name,
                controlType: cancel.Type,
                detail: $"'{cancel.Text}' is the dismiss action but the form's CancelButton is not set — Esc does not activate it.",
                fixSuggestion: "Set Form.CancelButton to this button."));

        return issues;
    }
}
