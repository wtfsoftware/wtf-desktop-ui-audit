using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// UX007: FontSizeOutlier — an interactive control whose font size deviates by
/// more than 1 pt from the modal size of its interactive siblings (2+ siblings
/// must share the modal size; a tie means deliberate mixed design — silent).
/// </summary>
public class FontSizeOutlierRule : IRule
{
    public string RuleId => "UX007";
    public string RuleName => "FontSizeOutlier";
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

        var byParent = controls
            .Where(c => UxTypes.IsInteractive(c.Type) && c.Visible && c.Enabled && c.FontSize > 0f)
            .GroupBy(c => c.ParentName ?? "none");

        foreach (var group in byParent)
        {
            var siblings = group.ToList();
            if (siblings.Count < 3) continue; // need room for a true minority

            var sizes = siblings
                .GroupBy(c => Math.Round(c.FontSize, 1))
                .Select(g => (Size: g.Key, Count: g.Count()))
                .OrderByDescending(x => x.Count)
                .ToList();
            if (sizes.Count < 2) continue;
            if (sizes.Count > 1 && sizes[0].Count == sizes[1].Count) continue; // deliberate mix
            if (sizes[0].Count < 2) continue;

            foreach (var c in siblings.Where(c => Math.Abs(Math.Round(c.FontSize, 1) - sizes[0].Size) > 1f))
                issues.Add(LayoutIssue.Create(
                    ruleId: "UX007",
                    ruleName: "FontSizeOutlier",
                    severity: Severity.Info,
                    controlName: c.Name,
                    controlType: c.Type,
                    detail: $"{c.Name} uses {c.FontSize:0.#} pt while its siblings in '{group.Key}' use {sizes[0].Size:0.#} pt.",
                    fixSuggestion: "Match the container's font size or make the emphasis deliberate for all controls."));
        }

        return issues;
    }
}
