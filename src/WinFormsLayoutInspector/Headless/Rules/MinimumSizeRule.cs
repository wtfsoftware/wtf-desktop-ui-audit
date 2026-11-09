using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.Rules;

/// <summary>
/// L007: MinimumSize — controls below minimum threshold (24px interactive, 15px container).
/// </summary>
public class MinimumSizeRule : IRule
{
    private const int MinInteractiveSize = 24;
    private const int MinContainerSize = 15;

    public string RuleId => "L007";
    public string RuleName => "MinimumSize";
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
        foreach (var c in controls)
        {
            if (c.Bounds.Width <= 0 || c.Bounds.Height <= 0) continue;

            var threshold = IsInteractiveControl(c.Type) ? MinInteractiveSize : MinContainerSize;

            if (c.Bounds.Width < threshold || c.Bounds.Height < threshold)
                issues.Add(LayoutIssue.Create("L007", "MinimumSize", Severity.Warning, c.Name, c.Type,
                    $"{c.Name} ({c.Bounds.Width}x{c.Bounds.Height}) is below minimum size threshold ({threshold}px). Users may not be able to interact with or see this control."));
        }
        return issues;
    }

    private static bool IsInteractiveControl(string type)
    {
        return type switch
        {
            "Button" or "RadioButton" or "CheckBox" or "LinkLabel" or "TabControl"
            or "TreeView" or "ListView" or "DataGridView" or "ListBox" or "ComboBox"
            or "TextBox" or "RichTextBox" => true,
            _ => false
        };
    }
}
