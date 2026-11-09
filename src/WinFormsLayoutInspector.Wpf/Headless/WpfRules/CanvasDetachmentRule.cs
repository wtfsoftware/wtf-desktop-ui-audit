using System.Drawing;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.WpfRules;

/// <summary>
/// WPF003: CanvasDetachment — controls in Canvas layout without explicit
/// Canvas.Left/Canvas.Top positioning (appear at 0,0 and likely overlap).
///
/// Detects:
/// - Multiple Canvas children all at origin (0,0) without explicit positioning
/// - Controls missing Canvas.GetLeft/Top which default to 0
/// </summary>
public class CanvasDetachmentRule : IRule
{
    public string RuleId => "WPF003";
    public string RuleName => "CanvasDetachment";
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
            if (group.FirstOrDefault()?.ParentType != "Canvas")
                continue;

            var canvasChildren = group.Where(c => c.Type != "Canvas").ToList();
            if (canvasChildren.Count < 2)
                continue;

            // Find children at origin without explicit position (Canvas default)
            var atOrigin = canvasChildren
                .Where(c => Math.Abs(c.Bounds.X) < 5 && Math.Abs(c.Bounds.Y) < 5)
                .ToList();

            if (atOrigin.Count > 1)
            {
                var names = string.Join(", ", atOrigin.Select(c => c.Name));
                issues.Add(LayoutIssue.Create(
                    ruleId: "WPF003",
                    ruleName: "CanvasDetachment",
                    severity: Severity.Error,
                    controlName: atOrigin[0].Name,
                    controlType: atOrigin[0].Type,
                    detail: $"Multiple Canvas children at origin (0,0): {names} — missing Canvas.Left/Canvas.Top positioning"));
            }
        }

        return issues;
    }
}
