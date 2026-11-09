using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// A11y007: ColorOnlyInfo — Information should not be conveyed by color alone.
/// </summary>
public class ColorOnlyInfoRule : IRule
{
    public string RuleId => "A11y007";
    public string RuleName => "ColorOnlyInfo";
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

        // Group by parent to find potential color-only indicators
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
            var errorIndicators = group.Where(c => c.Type == "PictureBox" && c.Bounds.Width < 20 && c.Bounds.Height < 20).ToList();

            foreach (var indicator in errorIndicators)
            {
                var nearbyText = group.Where(c => c.Type == "Label"
                    && Math.Abs(c.Bounds.X - indicator.Bounds.X) < 50
                    && Math.Abs(c.Bounds.Y - indicator.Bounds.Y) < 50).ToList();

                if (nearbyText.Count == 0)
                {
                    issues.Add(LayoutIssue.Create(
                        ruleId: "A11y007",
                        ruleName: "ColorOnlyInfo",
                        severity: Severity.Info,
                        controlName: indicator.Name,
                        controlType: indicator.Type,
                        detail: $"{indicator.Name} may convey information via color only. Add text label or icon for accessibility."));
                }
            }
        }

        return issues;
    }
}
