using System.Windows.Forms;
using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// UX008: EmptyGroupBox — a free-standing GroupBox larger than 50x50 px with no
/// visible children: a leftover from a removed feature or a hidden group whose
/// frame still occupies the layout.
/// </summary>
public class EmptyGroupBoxRule : IRule
{
    public string RuleId => "UX008";
    public string RuleName => "EmptyGroupBox";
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

        var parentsWithChildren = new HashSet<string>(
            controls.Where(c => c.ParentName != null).Select(c => c.ParentName!));

        foreach (var c in controls)
        {
            if (c.Type != "GroupBox" || !c.Visible) continue;
            if (c.Dock != DockStyle.None) continue; // docked frames are often intentional shells
            if (c.Size.Width <= 50 || c.Size.Height <= 50) continue;
            if (parentsWithChildren.Contains(c.Name)) continue;

            issues.Add(LayoutIssue.Create(
                ruleId: "UX008",
                ruleName: "EmptyGroupBox",
                severity: Severity.Info,
                controlName: c.Name,
                controlType: c.Type,
                detail: $"'{c.Text}' ({c.Size.Width}x{c.Size.Height}) contains no visible controls.",
                fixSuggestion: "Remove the GroupBox or set Visible = false together with its contents."));
        }

        return issues;
    }
}
