using System.Drawing;
using System.Windows.Forms;
using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Headless.Rules;

/// <summary>
/// L001: NoOverlaps — visible sibling controls must not intersect each other.
/// Only reports overlaps where both controls have Dock=DockStyle.None
/// (i.e. neither is participating in WinForms docking layout).
/// </summary>
public class NoOverlapsRule : IRule
{
    public string RuleId => "L001";
    public string RuleName => "NoOverlaps";
    public Severity DefaultSeverity => Severity.Error;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls);
    }

    /// <summary>
    /// Backward-compatible static method.
    /// </summary>
    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls)
    {
        var issues = new List<LayoutIssue>();

        var byParent = new Dictionary<string, List<ControlRect>>();
        foreach (var c in controls)
        {
            var key = c.ParentName ?? "none";
            if (!byParent.ContainsKey(key))
                byParent[key] = new List<ControlRect>();
            byParent[key].Add(c);
        }

        foreach (var group in byParent.Values)
        {
            // Only check controls that have no docking at all (Dock=None)
            // Docked controls (Fill, Top, Bottom, Left, Right) are expected to overlap.
            // Template chrome (WPF) is excluded: its state layers stack by design.
            var siblings = group.Where(c => c.Dock == DockStyle.None && !c.IsTemplateChrome && c.Bounds.Width > 0 && c.Bounds.Height > 0).ToList();

            for (int i = 0; i < siblings.Count; i++)
            {
                for (int j = i + 1; j < siblings.Count; j++)
                {
                    var a = siblings[i];
                    var b = siblings[j];

                    if (a.Bounds.IntersectsWith(b.Bounds))
                    {
                        issues.Add(LayoutIssue.Create(
                            ruleId: "L001",
                            ruleName: "NoOverlaps",
                            severity: Severity.Error,
                            controlName: a.Name,
                            controlType: a.Type,
                            detail: $"{a.Name} ({a.Bounds.Width}x{a.Bounds.Height}+{a.Bounds.X}+{a.Bounds.Y}) overlaps {b.Name} ({b.Bounds.Width}x{b.Bounds.Height}+{b.Bounds.X}+{b.Bounds.Y})"));
                    }
                }
            }
        }

        return issues;
    }
}
