using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Headless.Rules;

/// <summary>
/// L003: NoGaps — visible form area should be at least 80% covered by controls.
/// </summary>
public class NoGapsRule : IRule
{
    private const double MinCoverageRatio = 0.80;

    public string RuleId => "L003";
    public string RuleName => "NoGaps";
    public Severity DefaultSeverity => Severity.Warning;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls, context.FormSize);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls, System.Drawing.Size formSize)
    {
        var issues = new List<LayoutIssue>();

        var rootControls = controls.Where(c => c.Depth == 0).ToList();
        if (rootControls.Count == 0) return issues;

        int parentArea = formSize.Width * formSize.Height;
        if (parentArea <= 0) return issues;

        int coveredArea = rootControls.Sum(c => (c.Bounds.Width > 0 && c.Bounds.Height > 0)
            ? c.Bounds.Width * c.Bounds.Height : 0);

        var ratio = (double)coveredArea / parentArea;
        if (ratio < MinCoverageRatio)
        {
            var pct = ratio * 100;
            issues.Add(LayoutIssue.Create("L003", "NoGaps", Severity.Warning, "form", null,
                $"form coverage is {pct:F1}% ({coveredArea}/{parentArea} px²). Empty zones detected."));
        }

        return issues;
    }
}
