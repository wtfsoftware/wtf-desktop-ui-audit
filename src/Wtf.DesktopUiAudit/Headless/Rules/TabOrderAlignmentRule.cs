using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// A11y001: TabOrderAlignment — real TabIndex order should match visual
/// left-to-right / top-to-bottom order. Silent when TabIndex is unknown (-1,
/// older snapshots): array order is Z-order and proves nothing about tab order.
/// Duplicate TabIndex values are reported by UX001, not here.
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
            // Only tabbable interactive controls: TabStop=false and disabled controls
            // are skipped by the runtime tab walk (TabStop=false is UX003's finding).
            var interactive = group
                .Where(c => UxTypes.IsInteractive(c.Type) && c.TabStop && c.Enabled && c.Visible)
                .ToList();
            if (interactive.Count < 2) continue;

            // Unknown TabIndex anywhere in the group: order is unknowable, stay silent.
            if (interactive.Any(c => c.TabIndex < 0)) continue;

            // Actual focus order: ascending TabIndex (stable, matching the runtime's
            // tie-break by child position).
            var tabOrder = interactive.OrderBy(c => c.TabIndex).ToList();

            for (int i = 0; i < tabOrder.Count - 1; i++)
            {
                var current = tabOrder[i];
                var next = tabOrder[i + 1];
                if (current.TabIndex == next.TabIndex) continue; // tie: UX001 reports it

                // current gets focus before next but sits visually after it:
                // clearly below (row tolerance 10 px), or same row clearly to the right.
                bool isOutOfOrder = current.Bounds.Y > next.Bounds.Y + 10
                    || (Math.Abs(current.Bounds.Y - next.Bounds.Y) <= 10
                        && current.Bounds.X > next.Bounds.X + 10);

                if (isOutOfOrder)
                {
                    issues.Add(LayoutIssue.Create(
                        ruleId: "A11y001",
                        ruleName: "TabOrderAlignment",
                        severity: Severity.Warning,
                        controlName: current.Name,
                        controlType: current.Type,
                        detail: $"{current.Name} (TabIndex {current.TabIndex}) receives focus before {next.Name} (TabIndex {next.TabIndex}) but is visually after it. Tab order should follow visual reading order."));
                    break; // Report only once per container
                }
            }
        }

        return issues;
    }
}
