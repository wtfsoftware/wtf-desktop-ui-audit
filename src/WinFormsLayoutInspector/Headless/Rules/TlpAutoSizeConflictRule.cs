using System.Linq;
using System.Windows.Forms;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.Rules;

/// <summary>
/// L009: TlpAutoSizeConflict — AutoSize controls inside TableLayoutPanel conflict with fixed cell sizes.
/// </summary>
public class TlpAutoSizeConflictRule : IRule
{
    public string RuleId => "L009";
    public string RuleName => "TlpAutoSizeConflict";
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

        var tlpNames = controls.Where(c => c.Type == "TableLayoutPanel").Select(c => c.Name).ToHashSet();
        foreach (var c in controls)
        {
            if (!tlpNames.Contains(c.ParentName)) continue;
            if (!c.AutoSize) continue;
            if (c.Bounds.Width <= 0 || c.Bounds.Height <= 0) continue;

            issues.Add(LayoutIssue.Create("L009", "TlpAutoSizeConflict", Severity.Warning, c.Name, c.Type,
                $"{c.Name} has AutoSize=true inside a TableLayoutPanel. Fixed row/column sizes may clip or expand content unexpectedly. Consider Dock=Fill or removing AutoSize."));
        }
        return issues;
    }
}
