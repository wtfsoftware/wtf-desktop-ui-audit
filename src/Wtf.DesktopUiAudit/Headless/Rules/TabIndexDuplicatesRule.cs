using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// UX001: TabIndexDuplicates — two tabbable siblings sharing a TabIndex get an
/// ambiguous focus order (WinForms breaks the tie by child position, which the
/// designer shuffles when controls are re-added).
/// </summary>
public class TabIndexDuplicatesRule : IRule
{
    public string RuleId => "UX001";
    public string RuleName => "TabIndexDuplicates";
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

        var tabbable = controls
            .Where(c => UxTypes.IsInteractive(c.Type) && c.TabStop && c.Enabled && c.Visible
                        && c.TabIndex >= 0)
            .GroupBy(c => (Parent: c.ParentName ?? "none", c.TabIndex));

        foreach (var group in tabbable)
        {
            var siblings = group.ToList();
            if (siblings.Count < 2) continue;

            var names = string.Join(", ", siblings.Select(s => s.Name));
            issues.Add(LayoutIssue.Create(
                ruleId: "UX001",
                ruleName: "TabIndexDuplicates",
                severity: Severity.Warning,
                controlName: siblings[0].Name,
                controlType: siblings[0].Type,
                detail: $"{names} share TabIndex {group.Key.TabIndex} in '{group.Key.Parent}' — focus order between them is decided by child position, not intent.",
                fixSuggestion: "Give each control a unique TabIndex."));
        }

        return issues;
    }
}
