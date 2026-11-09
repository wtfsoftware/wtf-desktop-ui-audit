using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// A11y002: EmptyAccessibleName — Controls should have AccessibleName or meaningful Text.
/// </summary>
public class EmptyAccessibleNameRule : IRule
{
    public string RuleId => "A11y002";
    public string RuleName => "EmptyAccessibleName";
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

        var skipTypes = new[] { "Panel", "Label", "PictureBox", "ErrorProvider", "ToolTip", "Timer", "Menu", "ToolStripMenuItem", "ToolStrip", "StatusStrip", "MainMenu", "Form" };

        foreach (var c in controls)
        {
            if (skipTypes.Contains(c.Type)) continue;
            if (!string.IsNullOrEmpty(c.AccessibleName)) continue;
            if (!string.IsNullOrEmpty(c.Text)) continue;

            issues.Add(LayoutIssue.Create(
                ruleId: "A11y002",
                ruleName: "EmptyAccessibleName",
                severity: Severity.Warning,
                controlName: c.Name,
                controlType: c.Type,
                detail: $"{c.Name} ({c.Type}) has no AccessibleName or Text set. Screen readers cannot identify this control."));
        }

        return issues;
    }
}
