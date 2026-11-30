using System.Windows.Forms;
using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// UX005: DialogButtonPlacement — Windows dialog convention: the accept button
/// sits left of cancel, both in the bottom band, the group against the right
/// edge. Only fixed-border dialogs are checked (6 buttons max), so toolbars in
/// resizable windows never trip it. Silent without formInfo.
/// </summary>
public class DialogButtonPlacementRule : IRule
{
    public string RuleId => "UX005";
    public string RuleName => "DialogButtonPlacement";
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
        if (formInfo.BorderStyle is not (FormBorderStyle.FixedDialog or FormBorderStyle.FixedSingle))
            return issues;

        var buttons = controls
            .Where(c => c.Type == "Button" && c.Visible && c.Enabled && !string.IsNullOrWhiteSpace(c.Text))
            .ToList();
        if (buttons.Count == 0 || buttons.Count > 6) return issues;

        var accepts = buttons.Where(c => UxTypes.IsAcceptText(c.Text)).ToList();
        var cancels = buttons.Where(c => UxTypes.IsCancelText(c.Text)).ToList();
        if (accepts.Count == 0 || cancels.Count == 0) return issues;

        // Accept left of cancel ("OK Cancel", never "Cancel OK").
        var misplaced = accepts.FirstOrDefault(a => cancels.Any(c => a.Bounds.Left > c.Bounds.Left + 5));
        if (misplaced is not null)
            issues.Add(LayoutIssue.Create(
                ruleId: "UX005",
                ruleName: "DialogButtonPlacement",
                severity: Severity.Warning,
                controlName: misplaced.Name,
                controlType: misplaced.Type,
                detail: $"'{misplaced.Text}' is right of the cancel button — Windows convention places the accept button to the left of Cancel.",
                fixSuggestion: "Swap the buttons: accept first (left), cancel right."));

        // Bottom band: both groups within the lowest 80 px of the client area.
        var bottomLimit = formInfo.ClientSize.Height - 80;
        foreach (var b in accepts.Concat(cancels).Where(b => b.Bounds.Top < bottomLimit))
            issues.Add(LayoutIssue.Create(
                ruleId: "UX005",
                ruleName: "DialogButtonPlacement",
                severity: Severity.Warning,
                controlName: b.Name,
                controlType: b.Type,
                detail: $"'{b.Text}' is not in the bottom band of the dialog (Top {b.Bounds.Top}, expected >= {bottomLimit}) — dialog actions belong at the bottom edge.",
                fixSuggestion: "Move the button group to the bottom of the dialog."));

        // Cancel group against the right edge.
        var rightmostCancel = cancels.Max(c => c.Bounds.Right);
        if (rightmostCancel < formInfo.ClientSize.Width - 60)
            issues.Add(LayoutIssue.Create(
                ruleId: "UX005",
                ruleName: "DialogButtonPlacement",
                severity: Severity.Warning,
                controlName: cancels.First(c => c.Bounds.Right == rightmostCancel).Name,
                controlType: "Button",
                detail: $"The button group ends {formInfo.ClientSize.Width - rightmostCancel} px from the right edge — dialog buttons are right-aligned.",
                fixSuggestion: "Anchor the button group to the right edge."));

        return issues;
    }
}
