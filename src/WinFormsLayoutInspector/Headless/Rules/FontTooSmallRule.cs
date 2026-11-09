using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// A11y006: FontTooSmall — Body text should be at least 9pt, 12pt recommended.
/// </summary>
public class FontTooSmallRule : IRule
{
    private const float MinFontSizePt = 9f;

    public string RuleId => "A11y006";
    public string RuleName => "FontTooSmall";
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

        var textTypes = new[] { "Label", "Button", "TextBox", "ComboBox", "ListBox", "DataGridView", "ToolStripMenuItem", "LinkLabel" };

        foreach (var c in controls)
        {
            if (!textTypes.Contains(c.Type)) continue;
            if (c.FontSize <= 0) continue;

            if (c.FontSize < MinFontSizePt)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "A11y006",
                    ruleName: "FontTooSmall",
                    severity: Severity.Warning,
                    controlName: c.Name,
                    controlType: c.Type,
                    detail: $"{c.Name} has font size {c.FontSize}pt (minimum {MinFontSizePt}pt recommended for readability)."));
            }
        }

        return issues;
    }
}
