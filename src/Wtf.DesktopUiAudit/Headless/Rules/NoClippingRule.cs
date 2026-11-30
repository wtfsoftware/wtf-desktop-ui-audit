using System.Drawing;
using System.Windows.Forms;
using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Headless.Rules;

/// <summary>
/// L002: NoClipping — child controls must not extend beyond parent bounds.
/// </summary>
public class NoClippingRule : IRule
{
    public string RuleId => "L002";
    public string RuleName => "NoClipping";
    public Severity DefaultSeverity => Severity.Error;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls)
    {
        var issues = new List<LayoutIssue>();

        var byName = new Dictionary<string, ControlRect>();
        foreach (var c in controls)
            byName[c.Name] = c;

        foreach (var c in controls)
        {
            if (c.Depth == 0) continue;
            if (c.IsTemplateChrome) continue; // clipping inside a library template is the library's design
            if (c.Bounds.Width <= 0 || c.Bounds.Height <= 0) continue;
            if (c.Dock == DockStyle.Fill) continue;

            if (string.IsNullOrEmpty(c.ParentName) || !byName.TryGetValue(c.ParentName, out var parent)) continue;

            // Compare edges in absolute space: WPF bounds are root-absolute (child X is not
            // relative to this parent), and WinForms absolute bounds keep the same difference
            // as parent-relative ones. 1px tolerance: fractional layouts truncate each edge
            // to int independently and manufacture clips that do not exist.
            var rightExceed = c.AbsoluteBounds.Right - parent.AbsoluteBounds.Right;
            var bottomExceed = c.AbsoluteBounds.Bottom - parent.AbsoluteBounds.Bottom;

            if (rightExceed > 1)
                issues.Add(LayoutIssue.Create("L002", "NoClipping", Severity.Error, c.Name, c.Type,
                    $"{c.Name} clipped right ({c.AbsoluteBounds.Right} > {parent.AbsoluteBounds.Right})"));
            if (bottomExceed > 1)
                issues.Add(LayoutIssue.Create("L002", "NoClipping", Severity.Error, c.Name, c.Type,
                    $"{c.Name} clipped bottom ({c.AbsoluteBounds.Bottom} > {parent.AbsoluteBounds.Bottom})"));
        }

        return issues;
    }
}
