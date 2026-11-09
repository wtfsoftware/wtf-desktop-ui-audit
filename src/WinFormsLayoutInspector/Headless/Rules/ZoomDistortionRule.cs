using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// A11y010: ZoomDistortion — Layout should remain readable at 200% zoom.
/// </summary>
public class ZoomDistortionRule : IRule
{
    public string RuleId => "A11y010";
    public string RuleName => "ZoomDistortion";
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

        // Check for controls that would be clipped or unreadable at 200% zoom
        var smallControls = controls.Where(c => c.Bounds.Width < 40 || c.Bounds.Height < 30).ToList();

        foreach (var c in smallControls)
        {
            if (c.Type == "Label" || c.Type == "Button")
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "A11y010",
                    ruleName: "ZoomDistortion",
                    severity: Severity.Warning,
                    controlName: c.Name,
                    controlType: c.Type,
                    detail: $"{c.Name} ({c.Bounds.Width}x{c.Bounds.Height}) may become unreadable or clipped at 200% zoom. Consider larger minimum size."));
            }
        }

        return issues;
    }
}
