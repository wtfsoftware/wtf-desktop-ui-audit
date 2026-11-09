using System.Drawing;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.AvaloniaRules;

/// <summary>
/// AVAL001: AlignmentConflict — controls in a uniform layout container (Grid row/col, StackPanel)
/// should not mix HorizontalAlignment or VerticalAlignment values that cause unexpected sizing.
///
/// Detects:
/// - Grid children with conflicting HAlign/VAlign in same row/col
/// - StackPanel children with explicit Width/Height (conflicts with orientation)
/// - DockPanel last child ignoring Fill
/// </summary>
public class AlignmentConflictRule : IRule
{
    public string RuleId => "AVAL001";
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
                var gridChildren = group.Where(c => c.Type != "Grid").ToList();
                for (int i = 0; i < gridChildren.Count; i++)
                {
                    for (int j = i + 1; j < gridChildren.Count; j++)
                    {
                        var a = gridChildren[i];
                        var b = gridChildren[j];

                        if (a.Bounds.X == b.Bounds.X && a.Bounds.Y == b.Bounds.Y)
                        {
                            bool bothSmall = a.Bounds.Width < 100 && b.Bounds.Width < 100;
                            bool noAnchor = a.Anchor == System.Windows.Forms.AnchorStyles.None && b.Anchor == System.Windows.Forms.AnchorStyles.None;
                            bool samePos = a.MarginLeft == b.MarginLeft && a.MarginTop == b.MarginTop;

                            if (bothSmall && noAnchor && samePos)
                            {
                                issues.Add(LayoutIssue.Create(
                                    ruleId: "AVAL001",
                                    ruleName: "AlignmentConflict",
                                    severity: Severity.Warning,
                                    controlName: a.Name,
                                    controlType: a.Type,
                                    detail: $"{a.Name} and {b.Name} likely overlap in same Grid cell — consider explicit Grid.Row/Column or Stretch alignment"));
                            }
                        }
                    }
                }
            }

            if (parentType == "StackPanel")
            {
                foreach (var ctrl in group.Where(c => c.Type != "StackPanel"))
                {
                    if ((ctrl.Bounds.Width > 500 || ctrl.Bounds.Height > 500) && ctrl.Size.Width > 0 && ctrl.Size.Height > 0)
                    {
                        issues.Add(LayoutIssue.Create(
                            ruleId: "AVAL001",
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
                var children = group.Where(c => c.Type != "DockPanel").ToList();
                if (children.Count > 1)
                {
                    var lastChild = children.LastOrDefault();
                    if (lastChild is not null && lastChild.Bounds.Height > 10)
                    {
                        var totalWidth = children.Sum(c => c.Bounds.Width + c.MarginLeft + c.MarginRight);
                        var parentWidth = children.Any() ? children.Max(c => c.Bounds.X + c.Bounds.Width) : 0;

                        if (parentWidth > 0 && totalWidth > parentWidth * 0.3 && children.Count > 2)
                        {
                            issues.Add(LayoutIssue.Create(
                                ruleId: "AVAL001",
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
