using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.Rules;

/// <summary>
/// L006: AutoSizeCorrect — visible controls should not have zero or negative size.
/// </summary>
public class AutoSizeCorrectRule : IRule
{
    public string RuleId => "L006";
    public string RuleName => "AutoSizeCorrect";
    public Severity DefaultSeverity => Severity.Info;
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
            if (c.Bounds.Width <= 0 || c.Bounds.Height <= 0)
                issues.Add(LayoutIssue.Create("L006", "AutoSizeCorrect", Severity.Info, c.Name, c.Type,
                    $"{c.Name} has zero/negative size ({c.Bounds.Width}x{c.Bounds.Height}). Consider setting a valid size or removing AutoSize."));
        }
        return issues;
    }
}
