using System.Linq;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.Rules;

/// <summary>
/// L005: DockHierarchy — multiple Dock=Fill siblings on the same level is a layout conflict.
/// </summary>
public class DockHierarchyRule : IRule
{
    public string RuleId => "L005";
    public string RuleName => "DockHierarchy";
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
            var fills = group.Where(c => c.Dock == DockStyle.Fill).ToList();
            if (fills.Count > 1)
            {
                var names = string.Join(", ", fills.Select(f => f.Name).ToArray());
                issues.Add(LayoutIssue.Create("L005", "DockHierarchy", Severity.Warning, fills[0].Name, fills[0].Type,
                    $"Multiple Dock=Fill siblings ({fills.Count}) share parent: {names}. Only one Fill control is expected per container."));
            }
        }
        return issues;
    }
}
