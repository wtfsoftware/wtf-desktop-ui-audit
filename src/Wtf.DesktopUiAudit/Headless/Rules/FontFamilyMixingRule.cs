using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// UX006: FontFamilyMixing — sibling controls of the same type under one parent
/// rendered in different font families. Font inherits from the parent, so a
/// differing family is always an explicit assignment: leftover design noise.
/// </summary>
public class FontFamilyMixingRule : IRule
{
    public string RuleId => "UX006";
    public string RuleName => "FontFamilyMixing";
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

        var groups = controls
            .Where(c => c.Visible && !string.IsNullOrEmpty(c.FontFamily))
            .GroupBy(c => (Parent: c.ParentName ?? "none", c.Type));

        foreach (var group in groups)
        {
            var byFamily = group.GroupBy(c => c.FontFamily!).ToList();
            if (byFamily.Count < 2) continue;

            var majority = byFamily.OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First();
            foreach (var minority in byFamily.Where(g => g != majority))
            {
                var first = minority.First();
                var names = string.Join(", ", minority.Select(m => m.Name));
                issues.Add(LayoutIssue.Create(
                    ruleId: "UX006",
                    ruleName: "FontFamilyMixing",
                    severity: Severity.Warning,
                    controlName: first.Name,
                    controlType: first.Type,
                    detail: $"{names} use '{minority.Key}' while {majority.Count()} sibling {group.Key.Type}s in '{group.Key.Parent}' use '{majority.Key}' — mixed fonts read as an accident.",
                    fixSuggestion: "Remove the explicit Font assignment so it inherits, or align it with the siblings."));
            }
        }

        return issues;
    }
}
