using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// A11y001: TabOrderAlignment — Tab order should match visual left-to-right / top-to-bottom order.
/// </summary>
public class TabOrderAlignmentRule : IRule
{
    public string RuleId => "A11y001";
    public string RuleName => "TabOrderAlignment";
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

        // Group controls by parent
        var byParent = new Dictionary<string, List<ControlRect>>();
        foreach (var c in controls)
        {
            var key = c.ParentName ?? "none";
            if (!byParent.ContainsKey(key))
                byParent[key] = new List<ControlRect>();
            byParent[key].Add(c);
        }

        foreach (var group in byParent.Values)
        {
            // Only check controls that could have TabIndex (interactive)
            var interactive = group.Where(c => IsInteractiveType(c.Type)).ToList();
            if (interactive.Count < 2) continue;

            // Check if tab order (by position in array) matches visual order (left-to-right, then top-to-bottom)
            for (int i = 0; i < interactive.Count - 1; i++)
            {
                var current = interactive[i];
                var next = interactive[i + 1];

                // In WinForms, TabIndex determines tab order. We simulate this by checking if controls are in visual order.
                // A control at a lower Y should come first (top to bottom), or if same Y, lower X first.
                bool isOutOfOrder = false;

                // If current is below next, it's out of order
                if (current.Bounds.Y > next.Bounds.Y + 10)
                {
                    isOutOfOrder = true;
                }
                // If same row but current is to the right of next
                else if (Math.Abs(current.Bounds.Y - next.Bounds.Y) <= 10 && current.Bounds.X > next.Bounds.X + 10)
                {
                    isOutOfOrder = true;
                }

                if (isOutOfOrder)
                {
                    issues.Add(LayoutIssue.Create(
                        ruleId: "A11y001",
                        ruleName: "TabOrderAlignment",
                        severity: Severity.Warning,
                        controlName: current.Name,
                        controlType: current.Type,
                        detail: $"{current.Name} is visually after {next.Name} but may have lower TabIndex. Tab order should follow visual reading order."));
                    break; // Report only once per container
                }
            }
        }

        return issues;
    }

    private static bool IsInteractiveType(string type)
    {
        return type switch
        {
            "Button" or "TextBox" or "ComboBox" or "CheckBox" or "RadioButton" or "LinkLabel"
            or "ListBox" or "DataGridView" or "TreeView" or "TabControl" or "PictureBox"
            or "ProgressBar" or "DomainUpDown" or "CheckedListBox" => true,
            _ => false
        };
    }
}
