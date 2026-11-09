using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// PERF002: RenderTimeLimit — Forms should render within acceptable time.
/// </summary>
public class RenderTimeLimitRule : IRule
{
    private const int MaxRenderTimeMs = 500;

    public string RuleId => "PERF002";
    public string RuleName => "RenderTimeLimit";
    public Severity DefaultSeverity => Severity.Warning;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls, context.RenderTimeMs);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls, int renderTimeMs)
    {
        var issues = new List<LayoutIssue>();

        if (renderTimeMs > MaxRenderTimeMs)
        {
            issues.Add(LayoutIssue.Create(
                ruleId: "PERF002",
                ruleName: "RenderTimeLimit",
                severity: Severity.Warning,
                controlName: "form",
                controlType: "Form",
                detail: $"Form render took {renderTimeMs}ms (limit: {MaxRenderTimeMs}ms). Consider reducing control count or simplifying layout."));
        }

        return issues;
    }
}
