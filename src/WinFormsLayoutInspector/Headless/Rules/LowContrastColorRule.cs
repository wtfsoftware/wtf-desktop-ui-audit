using System.Drawing;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// A11y003: LowContrastColor — Text/background contrast must meet WCAG 2.2 AA (4.5:1 normal, 3:1 large).
/// </summary>
public class LowContrastColorRule : IRule
{
    public string RuleId => "A11y003";
    public string RuleName => "LowContrastColor";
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

        var textTypes = new[] { "Label", "Button", "TextBox", "ComboBox", "ListBox", "ListView", "DataGridView", "LinkLabel" };
        foreach (var c in controls.Where(c => textTypes.Contains(c.Type)))
        {
            if (c.ForeColor == null || c.BackColor == null)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "A11y003",
                    ruleName: "LowContrastColor",
                    severity: Severity.Warning,
                    controlName: c.Name,
                    controlType: c.Type,
                    detail: $"{c.Name} ({c.Type}) has no color data available at runtime. Foreground/background colors must be checked at runtime for WCAG contrast ratio (4.5:1 minimum for normal text)."));
                continue;
            }

            var ratio = ContrastRatio(c.ForeColor.Value, c.BackColor.Value);
            if (ratio < 4.5)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "A11y003",
                    ruleName: "LowContrastColor",
                    severity: Severity.Warning,
                    controlName: c.Name,
                    controlType: c.Type,
                    detail: $"{c.Name} ({c.Type}) text contrast {ratio:F2}:1 is below the WCAG 2.2 AA minimum of 4.5:1 (foreground {c.ForeColor.Value.Name}, background {c.BackColor.Value.Name})."));
            }
        }

        return issues;
    }

    private static double ContrastRatio(Color a, Color b)
    {
        var la = RelativeLuminance(a);
        var lb = RelativeLuminance(b);
        return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
    }

    private static double RelativeLuminance(Color c)
    {
        static double Channel(double v) => v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        return 0.2126 * Channel(c.R / 255.0) + 0.7152 * Channel(c.G / 255.0) + 0.0722 * Channel(c.B / 255.0);
    }
}
