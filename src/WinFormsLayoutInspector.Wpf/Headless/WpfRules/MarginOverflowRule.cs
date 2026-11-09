using System.Drawing;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.WpfRules;

/// <summary>
/// WPF002: MarginOverflow — controls with excessive margins that push content outside
/// the visible form/window bounds.
///
/// Detects:
/// - Margin > 50px on any side (excessive whitespace)
/// - Margin causing bounds to exceed parent dimensions
/// </summary>
public class MarginOverflowRule : IRule
{
    public string RuleId => "WPF002";
    public string RuleName => "MarginOverflow";
    public Severity DefaultSeverity => Severity.Warning;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls, context.FormSize);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls, Size formSize)
    {
        var issues = new List<LayoutIssue>();

        foreach (var ctrl in controls)
        {
            // Check excessive margins
            if (ctrl.MarginLeft > 50)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "WPF002",
                    ruleName: "MarginOverflow",
                    severity: Severity.Warning,
                    controlName: ctrl.Name,
                    controlType: ctrl.Type,
                    detail: $"{ctrl.Name} has excessive left margin ({ctrl.MarginLeft}px) — may push content outside visible area"));
            }

            if (ctrl.MarginTop > 50)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "WPF002",
                    ruleName: "MarginOverflow",
                    severity: Severity.Warning,
                    controlName: ctrl.Name,
                    controlType: ctrl.Type,
                    detail: $"{ctrl.Name} has excessive top margin ({ctrl.MarginTop}px) — may create unnecessary vertical whitespace"));
            }

            if (ctrl.MarginRight > 50)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "WPF002",
                    ruleName: "MarginOverflow",
                    severity: Severity.Warning,
                    controlName: ctrl.Name,
                    controlType: ctrl.Type,
                    detail: $"{ctrl.Name} has excessive right margin ({ctrl.MarginRight}px) — may extend beyond form bounds"));
            }

            if (ctrl.MarginBottom > 50)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "WPF002",
                    ruleName: "MarginOverflow",
                    severity: Severity.Warning,
                    controlName: ctrl.Name,
                    controlType: ctrl.Type,
                    detail: $"{ctrl.Name} has excessive bottom margin ({ctrl.MarginBottom}px) — may extend beyond form bounds"));
            }

            // Check if control + margins exceed form bounds
            int effectiveRight = ctrl.Bounds.X + ctrl.Bounds.Width + ctrl.MarginRight;
            int effectiveBottom = ctrl.Bounds.Y + ctrl.Bounds.Height + ctrl.MarginBottom;

            if (effectiveRight > formSize.Width + 10)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "WPF002",
                    ruleName: "MarginOverflow",
                    severity: Severity.Error,
                    controlName: ctrl.Name,
                    controlType: ctrl.Type,
                    detail: $"{ctrl.Name} extends beyond right form boundary ({effectiveRight}px vs {formSize.Width}px)"));
            }

            if (effectiveBottom > formSize.Height + 10)
            {
                issues.Add(LayoutIssue.Create(
                    ruleId: "WPF002",
                    ruleName: "MarginOverflow",
                    severity: Severity.Error,
                    controlName: ctrl.Name,
                    controlType: ctrl.Type,
                    detail: $"{ctrl.Name} extends beyond bottom form boundary ({effectiveBottom}px vs {formSize.Height}px)"));
            }
        }

        return issues;
    }
}
