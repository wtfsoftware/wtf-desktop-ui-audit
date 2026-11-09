using System.Linq;
using System.Windows.Forms;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.Rules;

/// <summary>
/// L010: TlpDockConflict — conflicting dock styles (Fill + Side) in same TableLayoutPanel cell.
/// </summary>
public class TlpDockConflictRule : IRule
{
    public string RuleId => "L010";
    public string RuleName => "TlpDockConflict";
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

        var tlpNames = controls.Where(c => c.Type == "TableLayoutPanel").Select(c => c.Name).ToHashSet();
        foreach (var entry in byParent)
        {
            if (!tlpNames.Contains(entry.Key)) continue;
            var group = entry.Value;

            var docks = group.Where(c => c.Dock != DockStyle.None).ToList();
            if (docks.Count < 2) continue;

            var hasFill = docks.Any(c => c.Dock == DockStyle.Fill);
            var hasSideDock = docks.Any(c => c.Dock is DockStyle.Top or DockStyle.Bottom or DockStyle.Left or DockStyle.Right);

            if (hasFill && hasSideDock)
            {
                var names = string.Join(", ", docks.Select(d => d.Name));
                issues.Add(LayoutIssue.Create("L010", "TlpDockConflict", Severity.Warning, docks[0].Name, docks[0].Type,
                    $"TableLayoutPanel children have conflicting dock styles ({names}). Controls in the same cell may interfere with layout."));
            }
        }
        return issues;
    }
}
