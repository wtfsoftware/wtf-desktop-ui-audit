using System.Text;

namespace Wtf.DesktopUiAudit.Reporters;

/// <summary>
/// Compact per-rule summary for agent and CI loops: one header line, one line per rule
/// (severity × count), up to <see cref="SamplesPerRule"/> sample locations each. Full
/// detail stays in json/html/sarif — this format exists so a re-run after every edit
/// costs the consumer a dozen lines instead of hundreds.
/// </summary>
public static class SummaryReporter
{
    public const int SamplesPerRule = 3;

    public static string Serialize(LayoutReport report)
    {
        var sb = new StringBuilder();
        // Machine-readable line: keep the framing ASCII-only (see P0 encoding fix).
        sb.AppendLine($"wtf-desktop-ui-audit: {report.TotalCount} issue(s) - " +
                      $"{report.ErrorCount} error, {report.WarningCount} warning, {report.InfoCount} info");

        foreach (var group in report.Issues
                     .GroupBy(i => i.RuleId)
                     .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var first = group.First();
            sb.AppendLine($"{group.Key} {first.RuleName} [{first.Severity}] x{group.Count()}");
            foreach (var issue in group.Take(SamplesPerRule))
                sb.AppendLine($"  {Location(issue)}: {OneLine(issue.Detail)}");
        }

        if (report.Issues.Count == 0)
            sb.AppendLine("PASS — no issues");
        return sb.ToString();
    }

    private static string Location(LayoutIssue issue) =>
        !string.IsNullOrEmpty(issue.FilePath) ? $"{Path.GetFileName(issue.FilePath)}:{issue.Line}"
        : !string.IsNullOrEmpty(issue.ControlName) ? issue.ControlName
        : "-";

    private static string OneLine(string detail)
    {
        var collapsed = detail.Replace("\r", "").Replace("\n", " ");
        return collapsed.Length > 100 ? collapsed[..97] + "..." : collapsed;
    }
}
