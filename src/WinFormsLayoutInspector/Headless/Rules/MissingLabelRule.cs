using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// A11y005: MissingLabel — Input controls should have an associated Label.
/// </summary>
public class MissingLabelRule : IRule
{
    public string RuleId => "A11y005";
    public string RuleName => "MissingLabel";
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

        var inputTypes = new[] { "TextBox", "ComboBox", "ListBox", "DataGridView", "CheckedListBox", "DomainUpDown", "NumericUpDown" };
        var labelTypes = new[] { "Label" };

        var labelNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var labelTexts = new List<(string text, int x, int y)>();
        foreach (var c in controls.Where(c => labelTypes.Contains(c.Type)))
        {
            labelNames.Add(c.Name);
            if (!string.IsNullOrEmpty(c.Text))
                labelTexts.Add((c.Text, c.Bounds.X, c.Bounds.Y));
        }

        foreach (var input in controls.Where(c => inputTypes.Contains(c.Type)))
        {
            var hasLabel = false;

            // Check 1: naming convention (txtFirstName -> lblFirstName)
            var baseName = input.Name.ToLowerInvariant();
            foreach (var prefix in new[] { "txt", "tb", "tbx", "txtbox" })
            {
                if (baseName.StartsWith(prefix) && baseName.Length > prefix.Length)
                {
                    var labelName = "lbl" + baseName.Substring(prefix.Length);
                    if (labelNames.Contains(labelName))
                    {
                        hasLabel = true;
                        break;
                    }
                }
            }

            // Check 2: a nearby Label with matching Text hint
            if (!hasLabel)
            {
                foreach (var (labelText, lx, ly) in labelTexts)
                {
                    var dx = Math.Abs(input.Bounds.X - lx);
                    var dy = Math.Abs(input.Bounds.Y - ly);
                    if (dx < 150 && dy < 30 && dx >= 0)
                    {
                        hasLabel = true;
                        break;
                    }
                }
            }

            if (!hasLabel && !string.IsNullOrEmpty(input.AccessibleName))
            {
                hasLabel = true; // AccessibleName serves as label
            }

            if (!hasLabel)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "A11y005",
                    ruleName: "MissingLabel",
                    severity: Severity.Error,
                    controlName: input.Name,
                    controlType: input.Type,
                    detail: $"{input.Name} ({input.Type}) has no associated Label control. Add a Label or set AccessibleName for accessibility."));
            }
        }

        return issues;
    }
}
