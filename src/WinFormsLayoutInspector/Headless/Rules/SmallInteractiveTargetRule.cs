using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// A11y004: SmallInteractiveTarget — Interactive controls should be at least 24x24 pixels for touch accessibility.
/// </summary>
public class SmallInteractiveTargetRule : IRule
{
    private const int MinTouchSize = 24;

    public string RuleId => "A11y004";
    public string RuleName => "SmallInteractiveTarget";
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

        var interactiveTypes = new[] { "Button", "CheckBox", "RadioButton", "ComboBox", "TextBox", "LinkLabel", "PictureBox", "DataGridView", "ListBox", "TreeView" };

        foreach (var c in controls)
        {
            if (!interactiveTypes.Contains(c.Type)) continue;
            if (c.Bounds.Width <= 0 || c.Bounds.Height <= 0) continue;

            if (c.Bounds.Width < MinTouchSize || c.Bounds.Height < MinTouchSize)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "A11y004",
                    ruleName: "SmallInteractiveTarget",
                    severity: Severity.Warning,
                    controlName: c.Name,
                    controlType: c.Type,
                    detail: $"{c.Name} ({c.Bounds.Width}x{c.Bounds.Height}) is below minimum touch target size ({MinTouchSize}x{MinTouchSize} px). Users may have difficulty interacting with this control."));
            }
        }

        return issues;
    }
}
