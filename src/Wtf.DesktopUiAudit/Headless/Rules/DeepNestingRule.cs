using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// PERF003: DeepNestingWarning — Excessive control nesting degrades performance.
/// </summary>
public class DeepNestingRule : IRule
{
    /// <summary>Configurable via <c>headless.controls.maxDepth</c> in .layoutguard.json.</summary>
    public const int DefaultMaxDepth = 8;

    /// <summary>Nesting threshold; overridden from config by <see cref="LayoutChecker.ApplyHeadlessConfig"/>.</summary>
    public int MaxDepth { get; set; } = DefaultMaxDepth;

    public string RuleId => "PERF003";
    public string RuleName => "DeepNesting";
    public Severity DefaultSeverity => Severity.Warning;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls, MaxDepth);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls) => Check(controls, DefaultMaxDepth);

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls, int maxDepth)
    {
        var issues = new List<LayoutIssue>();

        var deepest = controls.OrderByDescending(c => c.Depth).FirstOrDefault();
        if (deepest != null && deepest.Depth > maxDepth)
        {
            issues.Add(LayoutIssue.Create(
                ruleId: "PERF003",
                ruleName: "DeepNesting",
                severity: Severity.Warning,
                controlName: deepest.Name,
                controlType: deepest.Type,
                detail: $"{deepest.Name} is nested {deepest.Depth} levels deep (limit: {maxDepth}). Deep nesting degrades layout performance and maintainability."));
        }

        return issues;
    }
}
