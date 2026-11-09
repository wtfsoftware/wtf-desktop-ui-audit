using WinFormsLayoutInspector;

namespace WinFormsLayoutInspector.Cli;

/// <summary>
/// Compares two layout reports by RuleId+ControlName with multiset semantics:
/// issues only in <c>after</c> are regressions, only in <c>before</c> are fixes.
/// </summary>
static class ReportDiff
{
    public static (List<LayoutIssue> Added, List<LayoutIssue> Removed, int UnchangedCount) Compare(
        LayoutReport before, LayoutReport after)
    {
        var remaining = before.Issues.GroupBy(Key).ToDictionary(g => g.Key, g => g.Count());
        var added = new List<LayoutIssue>();
        var unchanged = 0;
        foreach (var issue in after.Issues)
        {
            var key = Key(issue);
            if (remaining.TryGetValue(key, out var left) && left > 0)
            {
                remaining[key] = left - 1;
                unchanged++;
            }
            else
            {
                added.Add(issue);
            }
        }

        // Whatever was not matched by an after-issue is a fix (decrement consumes each duplicate once).
        var removed = before.Issues.Where(i => remaining[Key(i)]-- > 0).ToList();
        return (added, removed, unchanged);
    }

    private static string Key(LayoutIssue issue) => $"{issue.RuleId}::{issue.ControlName}";
}
