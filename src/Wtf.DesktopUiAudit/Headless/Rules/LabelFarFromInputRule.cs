using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// UX009: LabelFarFromInput — an input control's nearest Label (same parent) is
/// more than 60 px away. A11y005's association band is loose (150 px), so these
/// pass as labeled yet read as unrelated to their field. Inputs with an
/// AccessibleName are exempt — an intentional label-less design.
/// </summary>
public class LabelFarFromInputRule : IRule
{
    public string RuleId => "UX009";
    public string RuleName => "LabelFarFromInput";
    public Severity DefaultSeverity => Severity.Info;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    private static readonly string[] InputTypes =
        { "TextBox", "ComboBox", "ListBox", "DataGridView", "CheckedListBox", "DomainUpDown", "NumericUpDown" };

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls)
    {
        var issues = new List<LayoutIssue>();

        var labelsByParent = controls
            .Where(c => c.Type == "Label" && c.Visible)
            .GroupBy(c => c.ParentName ?? "none")
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var input in controls)
        {
            if (!InputTypes.Contains(input.Type) || !input.Visible || !input.Enabled) continue;
            if (!string.IsNullOrEmpty(input.AccessibleName)) continue;
            if (!labelsByParent.TryGetValue(input.ParentName ?? "none", out var labels)) continue;

            // Edge gap: 0 on an axis when the rectangles overlap on that axis;
            // sqrt(gapX^2 + gapY^2) reduces to the straight gap when they do.
            var minGap = labels.Min(l =>
            {
                var gx = Math.Max(0, Math.Max(l.Bounds.Left - input.Bounds.Right, input.Bounds.Left - l.Bounds.Right));
                var gy = Math.Max(0, Math.Max(l.Bounds.Top - input.Bounds.Bottom, input.Bounds.Top - l.Bounds.Bottom));
                return Math.Sqrt(gx * gx + gy * gy);
            });

            if (minGap > 60)
                issues.Add(LayoutIssue.Create(
                    ruleId: "UX009",
                    ruleName: "LabelFarFromInput",
                    severity: Severity.Info,
                    controlName: input.Name,
                    controlType: input.Type,
                    detail: $"Nearest Label is ~{minGap:0} px from {input.Name} — the association is not visually obvious.",
                    fixSuggestion: "Move the Label adjacent to the input (left or above, within ~10 px)."));
        }

        return issues;
    }
}
