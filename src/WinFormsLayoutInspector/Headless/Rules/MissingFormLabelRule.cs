using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// A11y008: MissingFormLabel — Forms and containers should have accessible labels.
/// </summary>
public class MissingFormLabelRule : IRule
{
    public string RuleId => "A11y008";
    public string RuleName => "MissingFormLabel";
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

        var containerTypes = new[] { "Panel", "GroupBox", "UserControl", "TableLayoutPanel", "FlowLayoutPanel" };

        foreach (var c in controls)
        {
            if (!containerTypes.Contains(c.Type)) continue;
            if (c.Name.StartsWith("_", StringComparison.Ordinal) || c.Name.StartsWith("line", StringComparison.OrdinalIgnoreCase)
                || c.Name.StartsWith("separator", StringComparison.OrdinalIgnoreCase)) continue;

            bool hasNoName = string.IsNullOrEmpty(c.Name);
            bool hasNoAccessibleName = string.IsNullOrEmpty(c.AccessibleName) && string.IsNullOrEmpty(c.Text);

            if (hasNoName)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "A11y008",
                    ruleName: "MissingFormLabel",
                    severity: Severity.Warning,
                    controlName: null,
                    controlType: c.Type,
                    detail: $"{c.Type} has no Name set. Provide a descriptive Name for screen reader accessibility."));
            }
            else if (hasNoAccessibleName)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "A11y008",
                    ruleName: "MissingFormLabel",
                    severity: Severity.Warning,
                    controlName: c.Name,
                    controlType: c.Type,
                    detail: $"{c.Name} ({c.Type}) has no AccessibleName or Text set. Screen readers cannot identify this container."));
            }
        }

        return issues;
    }
}
