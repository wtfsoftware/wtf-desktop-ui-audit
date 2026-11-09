using System.Text;

namespace WinFormsLayoutInspector.Reporters;

public static class ConsoleReporter
{
    public static void Report(LayoutReport report, string formName = "")
    {
        var sb = new StringBuilder();

        sb.AppendLine("========================================================");
        var title = $"WinForms Layout Inspector - {formName}";
        sb.AppendLine(title);
        sb.AppendLine("========================================================");
        sb.AppendLine();

        var total = report.TotalCount;
        var errors = report.ErrorCount;
        var warnings = report.WarningCount;
        var infos = report.InfoCount;

        sb.AppendLine($"Total: {total} | Errors: {errors} | Warnings: {warnings} | Info: {infos} | Controls: {report.Controls.Count}");
        sb.AppendLine($"Status: {(report.IsPass ? "PASS" : "FAIL")}");
        sb.AppendLine();

        if (report.Issues.Count > 0)
        {
            var layoutIssues = report.Issues.Where(i => !i.RuleId.StartsWith("VIS", StringComparison.OrdinalIgnoreCase)).ToList();
            var visualIssues = report.Issues.Where(i => i.RuleId.StartsWith("VIS", StringComparison.OrdinalIgnoreCase)).ToList();

            if (layoutIssues.Count > 0)
            {
                foreach (var severity in new[] { Severity.Error, Severity.Warning, Severity.Info })
                {
                    var group = layoutIssues.Where(i => i.Severity == severity).ToList();
                    if (group.Count == 0) continue;

                    var label = severity == Severity.Error ? "ERROR" : severity == Severity.Warning ? "WARNING" : "INFO";
                    var prefix = severity == Severity.Error ? "X" : severity == Severity.Warning ? "W" : "I";
                    sb.AppendLine($"--- [{prefix}] {label} ({group.Count}) ---");
                    sb.AppendLine();

                    foreach (var issue in group)
                    {
                        sb.Append($"  [{issue.RuleId}] {issue.RuleName}");
                        if (!string.IsNullOrEmpty(issue.FilePath))
                            sb.Append($" ({Path.GetFileName(issue.FilePath)}:{issue.Line})");
                        if (!string.IsNullOrEmpty(issue.ControlName))
                            sb.Append($" @{issue.ControlName}");
                        sb.AppendLine();
                        sb.AppendLine($"    {issue.Detail}");
                        if (!string.IsNullOrEmpty(issue.FixSuggestion))
                            sb.AppendLine($"    FIX: {issue.FixSuggestion}");
                        sb.AppendLine();
                    }
                }
                sb.AppendLine("--------------------------------------------------------");
                sb.AppendLine();
            }

            if (visualIssues.Count > 0)
            {
                sb.AppendLine($"--- VISUAL ANALYSIS ({visualIssues.Count} issues) ---");
                sb.AppendLine();

                var visErrors = visualIssues.Where(i => i.Severity == Severity.Error).ToList();
                var visWarnings = visualIssues.Where(i => i.Severity == Severity.Warning).ToList();
                var visInfos = visualIssues.Where(i => i.Severity == Severity.Info).ToList();

                if (visErrors.Count > 0)
                {
                    sb.AppendLine($"  [VX] ERRORS ({visErrors.Count})");
                    sb.AppendLine();
                    foreach (var issue in visErrors)
                    {
                        sb.Append($"    [{issue.RuleId}] {issue.RuleName}");
                        if (!string.IsNullOrEmpty(issue.ControlName))
                            sb.Append($" @{issue.ControlName}");
                        sb.AppendLine();
                        sb.AppendLine($"      {issue.Detail}");
                        if (!string.IsNullOrEmpty(issue.FixSuggestion))
                            sb.AppendLine($"      FIX: {issue.FixSuggestion}");
                        sb.AppendLine();
                    }
                }

                if (visWarnings.Count > 0)
                {
                    sb.AppendLine($"  [VW] WARNINGS ({visWarnings.Count})");
                    sb.AppendLine();
                    foreach (var issue in visWarnings)
                    {
                        sb.Append($"    [{issue.RuleId}] {issue.RuleName}");
                        if (!string.IsNullOrEmpty(issue.ControlName))
                            sb.Append($" @{issue.ControlName}");
                        sb.AppendLine();
                        sb.AppendLine($"      {issue.Detail}");
                        sb.AppendLine();
                    }
                }

                if (visInfos.Count > 0)
                {
                    sb.AppendLine($"  [VI] INFO ({visInfos.Count})");
                    sb.AppendLine();
                    foreach (var issue in visInfos)
                    {
                        sb.Append($"    [{issue.RuleId}] {issue.RuleName}");
                        if (!string.IsNullOrEmpty(issue.ControlName))
                            sb.Append($" @{issue.ControlName}");
                        sb.AppendLine();
                        sb.AppendLine($"      {issue.Detail}");
                        sb.AppendLine();
                    }
                }

                sb.AppendLine("--------------------------------------------------------");
                sb.AppendLine();
            }

        }
        else
        {
            sb.AppendLine("No issues found. All checks passed.");
            sb.AppendLine();
        }

        sb.AppendLine($"Controls ({report.Controls.Count}):");
        sb.AppendLine();
        sb.AppendLine($"  {PadRight("Name", 20)} {PadRight("Type", 20)} {PadRight("Bounds", 15)} {PadRight("Dock", 10)} {PadRight("AutoSize", 10)}");
        sb.AppendLine();

        foreach (var c in report.Controls)
        {
            sb.Append($"  {PadRight(c.Name, 20)}");
            sb.Append($" {PadRight(c.Type, 20)}");
            sb.Append($" [{PadLeft(c.Bounds.Width.ToString(), 4)}x{PadLeft(c.Bounds.Height.ToString(), 4)}+{PadLeft(c.Bounds.X.ToString(), 4)}+{PadLeft(c.Bounds.Y.ToString(), 4)}]");
            sb.Append($" {PadRight(c.Dock.ToString(), 10)}");
            sb.Append($" {PadRight(c.AutoSize.ToString(), 10)}");
            sb.AppendLine();
        }

        Console.WriteLine(sb.ToString());
    }

    private static string PadRight(string s, int width)
    {
        return s.Length >= width ? s : s.PadRight(width);
    }

    private static string PadLeft(string s, int width)
    {
        return s.Length >= width ? s : s.PadLeft(width);
    }
}
