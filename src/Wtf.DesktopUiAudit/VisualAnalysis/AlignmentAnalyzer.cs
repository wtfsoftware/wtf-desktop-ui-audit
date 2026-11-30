namespace Wtf.DesktopUiAudit.VisualAnalysis;

/// <summary>
/// VIS003: Detects visual alignment issues among controls.
/// Checks if rows of controls (buttons, inputs) are properly aligned.
/// </summary>
public static class AlignmentAnalyzer
{
    /// <summary>
    /// Analyze screenshot for visual alignment issues.
    /// Controls that should be aligned but are visually offset.
    /// </summary>
    public static List<VisualIssue> Analyze(VisualContext context)
    {
        var issues = new List<VisualIssue>();
        var config = context.Config.Heuristic;

        if (!context.Config.Enabled)
            return issues;

        // Check alignment of buttons in horizontal rows
        var buttonIssues = CheckAlignmentByType(context, "Button", "Button", config.AlignmentStdDevThreshold,
            "Horizontal", config);
        issues.AddRange(buttonIssues);

        // Check alignment of TextBox/ComboBox/input controls
        var inputIssues = CheckAlignmentByType(context, "TextBox,ComboBox,ListBox,NumericUpDown", "Input",
            config.AlignmentStdDevThreshold, "Vertical", config);
        issues.AddRange(inputIssues);

        return issues;
    }

    private static List<VisualIssue> CheckAlignmentByType(VisualContext context, string typeFilter,
        string groupName, double threshold, string alignmentMode, HeuristicConfig config)
    {
        var issues = new List<VisualIssue>();
        var types = typeFilter.Split(',', StringSplitOptions.RemoveEmptyEntries);

        var controls = context.Controls
            .Where(c => c.Visible && !context.ShouldIgnoreControl(c) && types.Any(t => c.Type.Contains(t)))
            .ToList();

        if (controls.Count < 2)
            return issues;

        double[] centers;

        if (alignmentMode == "Horizontal")
        {
            // Group by Y proximity, then check X alignment within groups
            var groups = GroupByProximity(controls, c => c.AbsoluteBounds.Y, 30);
            foreach (var group in groups)
            {
                if (group.Count < 2) continue;

                centers = group.Select(c => (c.AbsoluteBounds.Left + c.AbsoluteBounds.Right) / 2.0).ToArray();
                var stddev = ComputeStdDev(centers);

                if (stddev > threshold)
                {
                    var outliers = centers.Where((c, i) => Math.Abs(c - centers.Average()) > stddev * 1.5)
                        .ToList();

                    if (outliers.Count > 0)
                    {
                        var outlierControls = group.Where(c => outliers.Contains((c.AbsoluteBounds.Left + c.AbsoluteBounds.Right) / 2.0)).ToList();
                        issues.Add(VisualIssue.Create(
                            ruleId: "VIS003",
                            ruleName: "VisualAlignmentIssue",
                            severity: Severity.Warning,
                            detail: $"{groupName} controls are not aligned: {group.Count} controls, " +
                                    $"X-stddev={stddev:F1}px (threshold: {threshold:F1}px), " +
                                    $"{outlierControls.Count} outlier(s) detected",
                            region: UnionBounds(group),
                            fixSuggestion: "Align controls using Layout > Align > Top/Bottom or " +
                                           "use TableLayoutPanel/FlowLayoutPanel for automatic alignment."));
                    }
                }
            }
        }
        else
        {
            // Group by X proximity, then check Y alignment within groups
            var groups = GroupByProximity(controls, c => c.AbsoluteBounds.X, 30);
            foreach (var group in groups)
            {
                if (group.Count < 2) continue;

                centers = group.Select(c => (c.AbsoluteBounds.Top + c.AbsoluteBounds.Bottom) / 2.0).ToArray();
                var stddev = ComputeStdDev(centers);

                if (stddev > threshold)
                {
                    var outliers = centers.Where((c, i) => Math.Abs(c - centers.Average()) > stddev * 1.5)
                        .ToList();

                    if (outliers.Count > 0)
                    {
                        issues.Add(VisualIssue.Create(
                            ruleId: "VIS003",
                            ruleName: "VisualAlignmentIssue",
                            severity: Severity.Warning,
                            detail: $"{groupName} controls are not vertically aligned: {group.Count} controls, " +
                                    $"Y-stddev={stddev:F1}px (threshold: {threshold:F1}px)",
                            region: UnionBounds(group),
                            fixSuggestion: "Align controls using Layout > Align > Left/Right or " +
                                           "use a panel with consistent margins."));
                    }
                }
            }
        }

        return issues;
    }

    private static List<List<T>> GroupByProximity<T>(IList<T> items, Func<T, int> getKey, int threshold)
    {
        if (items.Count == 0) return new List<List<T>>();

        var sorted = items.OrderBy(getKey).ToList();
        var groups = new List<List<T>>();
        var currentGroup = new List<T> { sorted[0] };

        for (int i = 1; i < sorted.Count; i++)
        {
            if (getKey(sorted[i]) - getKey(sorted[i - 1]) < threshold)
            {
                currentGroup.Add(sorted[i]);
            }
            else
            {
                groups.Add(currentGroup);
                currentGroup = new List<T> { sorted[i] };
            }
        }

        if (currentGroup.Count > 0)
            groups.Add(currentGroup);

        return groups;
    }

    private static double ComputeStdDev(IEnumerable<double> values)
    {
        var arr = values.ToArray();
        if (arr.Length == 0) return 0;

        double mean = arr.Average();
        double sum = arr.Select(v => (v - mean) * (v - mean)).Sum();
        return Math.Sqrt(sum / arr.Length);
    }

    private static Rect UnionBounds(IList<ControlRect> controls)
    {
        if (controls.Count == 0) return new Rect();

        int minX = controls.Min(c => c.AbsoluteBounds.X);
        int minY = controls.Min(c => c.AbsoluteBounds.Y);
        int maxX = controls.Max(c => c.AbsoluteBounds.Right);
        int maxY = controls.Max(c => c.AbsoluteBounds.Bottom);

        return new Rect(minX, minY, maxX - minX, maxY - minY);
    }
}
