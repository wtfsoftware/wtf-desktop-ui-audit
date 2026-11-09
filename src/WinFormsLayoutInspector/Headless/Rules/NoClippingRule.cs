using System.Drawing;
using System.Windows.Forms;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.Rules;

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
            if (c.Bounds.Width <= 0 || c.Bounds.Height <= 0) continue;
            if (c.Dock == DockStyle.Fill) continue;

            if (string.IsNullOrEmpty(c.ParentName) || !byName.TryGetValue(c.ParentName, out var parent)) continue;

            var rightExceed = (c.Bounds.X + c.Bounds.Width) - parent.Bounds.Width;
            var bottomExceed = (c.Bounds.Y + c.Bounds.Height) - parent.Bounds.Height;

            if (rightExceed > 0)
                issues.Add(LayoutIssue.Create("L002", "NoClipping", Severity.Error, c.Name, c.Type,
                    $"{c.Name} clipped right ({c.Bounds.X + c.Bounds.Width} > {parent.Bounds.Width})"));
            if (bottomExceed > 0)
                issues.Add(LayoutIssue.Create("L002", "NoClipping", Severity.Error, c.Name, c.Type,
                    $"{c.Name} clipped bottom ({c.Bounds.Y + c.Bounds.Height} > {parent.Bounds.Height})"));
        }

        return issues;
    }
}
