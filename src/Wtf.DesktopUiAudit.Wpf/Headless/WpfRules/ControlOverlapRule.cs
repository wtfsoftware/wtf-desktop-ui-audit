using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Headless.WpfRules;

/// <summary>
/// WPF004: ControlOverlap — two interactive controls from the same parent whose bounds
/// intersect: in WPF the later one swallows hit-testing, so the covered control becomes
/// unclickable. Unlike WinForms, overlays (badge on icon, watermark) are normal in WPF,
/// so only interactive-vs-interactive overlaps are reported — panels, images and text
/// may legally sit on top of each other.
/// </summary>
public class ControlOverlapRule : IRule
{
    public string RuleId => "WPF004";
    public string RuleName => "ControlOverlap";
    public Severity DefaultSeverity => Severity.Error;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    // Intersection smaller than this is treated as layout rounding, not an overlap.
    private const double MinOverlapArea = 4;

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls)
    {
        var issues = new List<LayoutIssue>();

        foreach (var group in controls.GroupBy(c => c.ParentName ?? "none"))
        {
            var interactive = group
                .Where(c => WpfInteractiveTypes.IsInteractive(c.Type)
                            && c.Bounds.Width > 0 && c.Bounds.Height > 0)
                .ToList();

            for (int i = 0; i < interactive.Count; i++)
            {
                for (int j = i + 1; j < interactive.Count; j++)
                {
                    var a = interactive[i];
                    var b = interactive[j];
                    var overlap = System.Drawing.Rectangle.Intersect(a.Bounds, b.Bounds);
                    if (overlap.Width * overlap.Height <= MinOverlapArea)
                        continue;

                    issues.Add(LayoutIssue.Create(
                        ruleId: "WPF004",
                        ruleName: "ControlOverlap",
                        severity: Severity.Error,
                        controlName: a.Name,
                        controlType: a.Type,
                        detail: $"{a.Name} ({a.Type}) overlaps {b.Name} ({b.Type}) by {overlap.Width}x{overlap.Height}px — the later control steals mouse clicks and keyboard focus never reaches the covered one. Fix the container (Grid.Row/Column, margins) or make one control non-interactive."));
                }
            }
        }

        return issues;
    }
}

/// <summary>
/// Control types that receive user input in WPF; shared by WPF004/WPF005.
/// </summary>
internal static class WpfInteractiveTypes
{
    public static bool IsInteractive(string type) => type switch
    {
        "Button" or "TextBox" or "PasswordBox" or "CheckBox" or "RadioButton"
            or "ComboBox" or "Slider" or "ListBox" or "ListView" or "TreeView"
            or "DatePicker" or "Calendar" or "Hyperlink" or "ToggleButton"
            or "RepeatButton" or "TabControl" or "Menu" or "MenuItem" => true,
        _ => false,
    };
}
