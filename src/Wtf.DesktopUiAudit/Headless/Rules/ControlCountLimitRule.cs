using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// PERF001: ControlCountLimit — Forms should not have excessive controls.
/// </summary>
public class ControlCountLimitRule : IRule
{
    /// <summary>Configurable via <c>headless.controls.maxControlCount</c> in .layoutguard.json.</summary>
    public const int DefaultMaxControls = 100;

    /// <summary>Control-count threshold; overridden from config by <see cref="LayoutChecker.ApplyHeadlessConfig"/>.</summary>
    public int MaxControls { get; set; } = DefaultMaxControls;

    public string RuleId => "PERF001";
    public string RuleName => "ControlCountLimit";
    public Severity DefaultSeverity => Severity.Warning;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls, MaxControls);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls) => Check(controls, DefaultMaxControls);

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls, int maxControls)
    {
        var issues = new List<LayoutIssue>();

        if (controls.Count > maxControls)
        {
            issues.Add(LayoutIssue.Create(
                ruleId: "PERF001",
                ruleName: "ControlCountLimit",
                severity: Severity.Warning,
                controlName: "form",
                controlType: "Form",
                detail: $"Form has {controls.Count} controls (limit: {maxControls}). Consider using virtualization or splitting into multiple forms."));
        }

        return issues;
    }
}
