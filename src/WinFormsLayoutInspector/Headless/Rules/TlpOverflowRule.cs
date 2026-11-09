using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.Rules;

/// <summary>
/// L008: TlpOverflow — children of TableLayoutPanel must not overflow container bounds.
/// </summary>
public class TlpOverflowRule : IRule
{
    public string RuleId => "L008";
    public string RuleName => "TlpOverflow";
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

        var tlpControls = controls.Where(c => c.Type == "TableLayoutPanel").ToList();
        foreach (var tlp in tlpControls)
        {
            var children = controls.Where(c => c.ParentName == tlp.Name).ToList();
            foreach (var child in children)
            {
                if (child.Bounds.Width <= 0 || child.Bounds.Height <= 0) continue;
                if (child.Bounds.Right > tlp.Bounds.Width)
                    issues.Add(LayoutIssue.Create("L008", "TlpOverflow", Severity.Error, child.Name, child.Type,
                        $"{child.Name} overflows TableLayoutPanel horizontally ({child.Bounds.Right} > {tlp.Bounds.Width})"));
                if (child.Bounds.Bottom > tlp.Bounds.Height)
                    issues.Add(LayoutIssue.Create("L008", "TlpOverflow", Severity.Error, child.Name, child.Type,
                        $"{child.Name} overflows TableLayoutPanel vertically ({child.Bounds.Bottom} > {tlp.Bounds.Height})"));
            }
        }
        return issues;
    }
}
