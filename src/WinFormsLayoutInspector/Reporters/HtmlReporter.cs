using System.Text;

namespace WinFormsLayoutInspector.Reporters;

/// <summary>
/// HTML reporter — generates a styled HTML report for browsing in a browser.
/// </summary>
public static class HtmlReporter
{
    public static string Generate(LayoutReport report, string formName = "")
    {
        var sb = new StringBuilder();

        sb.AppendLine("<!DOCTYPE html>");
        sb.AppendLine("<html lang=\"en\">");
        sb.AppendLine("<head>");
        sb.AppendLine("  <meta charset=\"UTF-8\">");
        sb.AppendLine("  <meta name=\"viewport\" content=\"width=device-width, initial-scale=1.0\">");
        sb.AppendLine($"  <title>Layout Report — {Escape(formName)}</title>");
        sb.AppendLine("  <style>");
        sb.AppendLine("    body { font-family: 'Segoe UI', system-ui, sans-serif; margin: 0; padding: 20px; background: #f5f5f5; }");
        sb.AppendLine("    .container { max-width: 1200px; margin: 0 auto; }");
        sb.AppendLine("    h1 { color: #333; border-bottom: 2px solid #007acc; padding-bottom: 10px; }");
        sb.AppendLine("    .status { display: inline-block; padding: 6px 16px; border-radius: 4px; font-weight: bold; font-size: 14px; }");
        sb.AppendLine("    .status.pass { background: #d4edda; color: #155724; }");
        sb.AppendLine("    .status.fail { background: #f8d7da; color: #721c24; }");
        sb.AppendLine("    .summary { display: flex; gap: 12px; margin: 16px 0; flex-wrap: wrap; }");
        sb.AppendLine("    .summary-card { background: white; padding: 12px 20px; border-radius: 8px; box-shadow: 0 1px 3px rgba(0,0,0,0.1); }");
        sb.AppendLine("    .summary-card .count { font-size: 28px; font-weight: bold; }");
        sb.AppendLine("    .summary-card .label { font-size: 12px; color: #666; text-transform: uppercase; }");
        sb.AppendLine("    .card { background: white; border-radius: 8px; box-shadow: 0 1px 3px rgba(0,0,0,0.1); margin: 16px 0; overflow: hidden; }");
        sb.AppendLine("    .card-header { padding: 12px 20px; font-weight: bold; font-size: 16px; border-bottom: 1px solid #eee; }");
        sb.AppendLine("    .issue { padding: 12px 20px; border-bottom: 1px solid #eee; }");
        sb.AppendLine("    .issue:last-child { border-bottom: none; }");
        sb.AppendLine("    .issue.error { border-left: 4px solid #dc3545; background: #fff5f5; }");
        sb.AppendLine("    .issue.warning { border-left: 4px solid #ffc107; background: #fffdf5; }");
        sb.AppendLine("    .issue.info { border-left: 4px solid #17a2b8; background: #f0f9ff; }");
        sb.AppendLine("    .rule-id { font-family: 'Consolas', monospace; font-size: 12px; color: #666; }");
        sb.AppendLine("    .rule-name { font-weight: bold; margin-left: 8px; }");
        sb.AppendLine("    .detail { margin-top: 8px; color: #555; }");
        sb.AppendLine("    .fix { margin-top: 4px; color: #007acc; font-size: 13px; }");
        sb.AppendLine("    .meta { font-size: 11px; color: #999; margin-left: 8px; }");
        sb.AppendLine("    table { width: 100%; border-collapse: collapse; font-size: 13px; }");
        sb.AppendLine("    th { background: #f8f9fa; text-align: left; padding: 8px 12px; border-bottom: 2px solid #dee2e6; }");
        sb.AppendLine("    td { padding: 6px 12px; border-bottom: 1px solid #eee; }");
        sb.AppendLine("    code { background: #f0f0f0; padding: 2px 6px; border-radius: 3px; font-family: 'Consolas', monospace; font-size: 12px; }");
        sb.AppendLine("    .footer { margin-top: 24px; padding-top: 16px; border-top: 1px solid #ddd; color: #999; font-size: 12px; }");
        sb.AppendLine("  </style>");
        sb.AppendLine("</head>");
        sb.AppendLine("<body>");
        sb.AppendLine("  <div class=\"container\">");

        // Title
        sb.AppendLine($"    <h1>Layout Report: {Escape(formName)}</h1>");

        // Status
        var statusClass = report.IsPass ? "pass" : "fail";
        var statusText = report.IsPass ? "PASS" : "FAIL";
        sb.AppendLine($"    <span class=\"status {statusClass}\">{statusText}</span>");

        // Summary cards
        sb.AppendLine("    <div class=\"summary\">");
        sb.AppendLine($"      <div class=\"summary-card\"><div class=\"count\">{report.TotalCount}</div><div class=\"label\">Total</div></div>");
        sb.AppendLine($"      <div class=\"summary-card\" style=\"color:#dc3545\"><div class=\"count\">{report.ErrorCount}</div><div class=\"label\">Errors</div></div>");
        sb.AppendLine($"      <div class=\"summary-card\" style=\"color:#ffc107\"><div class=\"count\">{report.WarningCount}</div><div class=\"label\">Warnings</div></div>");
        sb.AppendLine($"      <div class=\"summary-card\" style=\"color:#17a2b8\"><div class=\"count\">{report.InfoCount}</div><div class=\"label\">Info</div></div>");
        sb.AppendLine($"      <div class=\"summary-card\"><div class=\"count\">{report.Controls.Count}</div><div class=\"label\">Controls</div></div>");
        sb.AppendLine("    </div>");

        // Issues
        if (report.Issues.Count > 0)
        {
            var layoutIssues = report.Issues.Where(i => !i.RuleId.StartsWith("VIS", StringComparison.OrdinalIgnoreCase)).ToList();
            var visualIssues = report.Issues.Where(i => i.RuleId.StartsWith("VIS", StringComparison.OrdinalIgnoreCase)).ToList();

            if (layoutIssues.Count > 0)
            {
                sb.AppendLine("    <div class=\"card\">");
                sb.AppendLine("      <div class=\"card-header\">Layout Issues</div>");
                foreach (var issue in layoutIssues)
                {
                    var cls = issue.Severity == Severity.Error ? "error" : issue.Severity == Severity.Warning ? "warning" : "info";
                    sb.AppendLine($"      <div class=\"issue {cls}\">");
                    sb.AppendLine($"        <span class=\"rule-id\">[{issue.RuleId}]</span>");
                    sb.AppendLine($"        <span class=\"rule-name\">{Escape(issue.RuleName)}</span>");
                    sb.AppendLine($"        <span class=\"meta\">");
                    if (!string.IsNullOrEmpty(issue.FilePath))
                        sb.Append($"{Escape(Path.GetFileName(issue.FilePath))}:{issue.Line} ");
                    if (!string.IsNullOrEmpty(issue.ControlName))
                        sb.Append($"@{Escape(issue.ControlName)}");
                    sb.AppendLine("</span>");
                    sb.AppendLine($"        <div class=\"detail\">{Escape(issue.Detail)}</div>");
                    if (!string.IsNullOrEmpty(issue.FixSuggestion))
                        sb.AppendLine($"        <div class=\"fix\">FIX: {Escape(issue.FixSuggestion)}</div>");
                    sb.AppendLine($"      </div>");
                }
                sb.AppendLine("    </div>");
            }

            // Visual analysis section
            if (visualIssues.Count > 0)
            {
                sb.AppendLine("    <div class=\"card\">");
                sb.AppendLine("      <div class=\"card-header\">Visual Analysis (" + visualIssues.Count + " issues)</div>");
                foreach (var issue in visualIssues)
                {
                    var cls = issue.Severity == Severity.Error ? "error" : issue.Severity == Severity.Warning ? "warning" : "info";
                    sb.AppendLine($"      <div class=\"issue {cls}\">");
                    sb.AppendLine($"        <span class=\"rule-id\">[{issue.RuleId}]</span>");
                    sb.AppendLine($"        <span class=\"rule-name\">{Escape(issue.RuleName)}</span>");
                    sb.AppendLine($"        <span class=\"meta\">");
                    if (!string.IsNullOrEmpty(issue.ControlName))
                        sb.Append($"@{Escape(issue.ControlName)}");
                    sb.AppendLine("</span>");
                    sb.AppendLine($"        <div class=\"detail\">{Escape(issue.Detail)}</div>");
                    if (!string.IsNullOrEmpty(issue.FixSuggestion))
                        sb.AppendLine($"        <div class=\"fix\">FIX: {Escape(issue.FixSuggestion)}</div>");
                    sb.AppendLine($"      </div>");
                }
                sb.AppendLine("    </div>");
            }
        }

        // Controls table
        sb.AppendLine("    <div class=\"card\">");
        sb.AppendLine($"      <div class=\"card-header\">Controls ({report.Controls.Count})</div>");
        sb.AppendLine("      <table>");
        sb.AppendLine("        <thead><tr><th>Name</th><th>Type</th><th>Bounds</th><th>Parent</th><th>Depth</th><th>Size</th><th>AutoSize</th></tr></thead>");
        sb.AppendLine("        <tbody>");
        foreach (var c in report.Controls)
        {
            sb.AppendLine($"          <tr>");
            sb.AppendLine($"            <td><code>{Escape(c.Name)}</code></td>");
            sb.AppendLine($"            <td>{Escape(c.Type)}</td>");
            sb.AppendLine($"            <td>{c.Bounds.Width}x{c.Bounds.Height}+{c.Bounds.X}+{c.Bounds.Y}</td>");
            sb.AppendLine($"            <td>{Escape(c.ParentName ?? "")}</td>");
            sb.AppendLine($"            <td>{c.Depth}</td>");
            sb.AppendLine($"            <td>{c.Size.Width}x{c.Size.Height}</td>");
            sb.AppendLine($"            <td>{c.AutoSize}</td>");
            sb.AppendLine($"          </tr>");
        }
        sb.AppendLine("        </tbody>");
        sb.AppendLine("      </table>");
        sb.AppendLine("    </div>");

        // Footer
        sb.AppendLine("    <div class=\"footer\">");
        sb.AppendLine("      Generated by WinForms Layout Inspector");
        sb.AppendLine("    </div>");
        sb.AppendLine("  </div>");
        sb.AppendLine("</body>");
        sb.AppendLine("</html>");

        return sb.ToString();
    }

    public static void Save(LayoutReport report, string filePath, string formName = "")
    {
        var html = Generate(report, formName);
        File.WriteAllText(filePath, html);
    }

    private static string Escape(string s)
    {
        return s
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;")
            .Replace("'", "&#39;");
    }
}
