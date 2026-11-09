using System.Drawing;
using System.Windows.Forms;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.Rules;

/// <summary>
/// L004: ScrollAccessible — container content that overflows should have AutoScroll.
/// </summary>
public class ScrollAccessibleRule : IRule
{
    public string RuleId => "L004";
    public string RuleName => "ScrollAccessible";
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

        var parentToChildren = new Dictionary<string, List<ControlRect>>();
        foreach (var c in controls)
        {
            var parentKey = c.ParentName ?? "none";
            if (!parentToChildren.ContainsKey(parentKey))
                parentToChildren[parentKey] = new List<ControlRect>();
            parentToChildren[parentKey].Add(c);
        }

        var containerTypes = new[] { "Panel", "GroupBox", "UserControl" };
        foreach (var c in controls)
        {
            if (!containerTypes.Contains(c.Type)) continue;
            if (c.Bounds.Width <= 0 || c.Bounds.Height <= 0) continue;
            if (!c.Visible) continue;

            var children = parentToChildren.GetValueOrDefault(c.Name, new());
            if (children.Count == 0) continue;

            var topDown = children.Where(child => child.Dock == DockStyle.Top || child.Dock == DockStyle.None)
                .OrderBy(child => child.Bounds.Y).ToList();
            if (topDown.Count == 0) continue;

            var lowestBottom = topDown.Max(child => child.Bounds.Y + child.Bounds.Height);
            if (lowestBottom > c.Bounds.Height)
                issues.Add(LayoutIssue.Create("L004", "ScrollAccessible", Severity.Warning, c.Name,
                    c.Type,
                    $"{c.Name} content extends to {lowestBottom}px but container is {c.Bounds.Height}px. Ensure AutoScroll is enabled."));
        }

        return issues;
    }
}
