using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.WpfRules;

/// <summary>
/// WPF001: AlignmentConflict — controls in a uniform layout container (Grid row/col, StackPanel)
/// should not mix HorizontalAlignment or VerticalAlignment values that cause unexpected sizing.
///
/// Detects:
/// - Grid children with conflicting HAlign/VAlign (stretch vs left/right) in same row/col
/// - StackPanel children with Width/Height explicitly set (conflicts with orientation)
/// - DockPanel last child ignoring Fill
/// </summary>
public class AlignmentConflictRule : IRule
{
    public string RuleId => "WPF001";
    public string RuleName => "AlignmentConflict";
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
            var parentType = group.FirstOrDefault()?.ParentType ?? "";

            if (parentType == "Grid")
            {
                // Check for conflicting alignments in same Grid cell
                var gridControls = group.Where(c => c.Type != "Grid").ToList();
                for (int i = 0; i < gridControls.Count; i++)
                {
                    for (int j = i + 1; j < gridControls.Count; j++)
                    {
                        var a = gridControls[i];
                        var b = gridControls[j];

                        // Both at same row/col with conflicting alignment
                        if (a.MarginLeft == b.MarginLeft && a.MarginTop == b.MarginTop)
                        {
                            // Check if margins represent Grid positioning
                            bool conflictHAlign = a.Anchor != System.Windows.Forms.AnchorStyles.Left &&
                                                  a.Anchor != System.Windows.Forms.AnchorStyles.Right &&
                                                  b.Anchor != System.Windows.Forms.AnchorStyles.Left &&
                                                  b.Anchor != System.Windows.Forms.AnchorStyles.Right;

                            if (conflictHAlign && a.Bounds.Width < 100 && b.Bounds.Width < 100)
                            {
                                issues.Add(LayoutIssue.Create(
                                    ruleId: "WPF001",
                                    ruleName: "AlignmentConflict",
                                    severity: Severity.Warning,
                                    controlName: a.Name,
                                    controlType: a.Type,
                                    detail: $"{a.Name} and {b.Name} may conflict in same Grid cell — consider explicit Grid.Row/Column or Stretch alignment"));
                            }
                        }
                    }
                }
            }

            if (parentType == "StackPanel")
            {
                // StackPanel children with fixed dimensions conflict with panel orientation
                foreach (var ctrl in group.Where(c => c.Type != "StackPanel"))
                {
                    if ((ctrl.Bounds.Width > 500 || ctrl.Bounds.Height > 500) && ctrl.Size.Width > 0 && ctrl.Size.Height > 0)
                    {
                        issues.Add(LayoutIssue.Create(
                            ruleId: "WPF001",
                            ruleName: "AlignmentConflict",
                            severity: Severity.Warning,
                            controlName: ctrl.Name,
                            controlType: ctrl.Type,
                            detail: $"{ctrl.Name} has large fixed size in StackPanel — consider using UniformGrid or DockPanel instead"));
                    }
                }
            }

            if (parentType == "DockPanel")
            {
                // Last child in DockPanel should have Dock=Fill (represented as no anchor in our model)
                var children = group.Where(c => c.Type != "DockPanel").ToList();
                if (children.Count > 1)
                {
                    var lastChild = children.LastOrDefault();
                    var secondLast = children[children.Count - 2];

                    if (lastChild is not null && lastChild.Bounds.Height > 10)
                    {
                        bool lastChildNotFilling = lastChild.Anchor == System.Windows.Forms.AnchorStyles.None &&
                                                    lastChild.Bounds.Width < 500;

                        // Simplified: warn if multiple children exist but none span full width
                        var totalWidth = children.Sum(c => c.Bounds.Width + c.MarginLeft + c.MarginRight);
                        var parentWidth = group.Any() ? children.Max(c => c.Bounds.X + c.Bounds.Width) : 0;

                        if (parentWidth > 0 && totalWidth > parentWidth * 0.3 && children.Count > 2)
                        {
                            issues.Add(LayoutIssue.Create(
                                ruleId: "WPF001",
                                ruleName: "AlignmentConflict",
                                severity: Severity.Info,
                                controlName: lastChild.Name,
                                controlType: lastChild.Type,
                                detail: $"{lastChild.Name} may not fill remaining DockPanel space — consider Dock=Fill for last child"));
                        }
                    }
                }
            }
        }

        return issues;
    }
}
