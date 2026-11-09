namespace WinFormsLayoutInspector.Reporters;

/// <summary>
/// GitHub Actions reporter — outputs annotations that GitHub Actions parses automatically.
/// </summary>
public static class GitHubActionsReporter
{
    public static void Report(LayoutReport report, string formName = "Form")
    {
        foreach (var issue in report.Issues)
        {
            var annotationType = issue.Severity == Severity.Error ? "::error" : "::warning";
            var filePart = issue.FilePath != null ? $" file={issue.FilePath}" : "";
            var linePart = issue.Line != null ? $",line={issue.Line}" : "";
            var title = $"{issue.RuleId} {issue.RuleName}";
            var message = issue.Detail.Replace("\n", " ").Replace("\r", "").Replace("'", "\"");

            if (issue.Region.HasValue)
            {
                var r = issue.Region.Value;
                message += $" | Region: [{r.X},{r.Y},{r.Width}x{r.Height}]";
            }

            Console.WriteLine($"{annotationType}{filePart}{linePart},title={title}::{message}");
        }
    }

    public static void ReportFile(LayoutReport report, string filePath, string formName = "Form")
    {
        var lines = new List<string>();
        foreach (var issue in report.Issues)
        {
            var annotationType = issue.Severity == Severity.Error ? "::error" : "::warning";
            var filePart = issue.FilePath != null ? $" file={issue.FilePath}" : "";
            var linePart = issue.Line != null ? $",line={issue.Line}" : "";
            var title = $"{issue.RuleId} {issue.RuleName}";
            var message = issue.Detail.Replace("\n", " ").Replace("\r", "").Replace("'", "\"");

            if (issue.Region.HasValue)
            {
                var r = issue.Region.Value;
                message += $" | Region: [{r.X},{r.Y},{r.Width}x{r.Height}]";
            }

            lines.Add($"{annotationType}{filePart}{linePart},title={title}::{message}");
        }
        File.WriteAllLines(filePath, lines);
    }
}
