using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinFormsLayoutInspector.Reporters;

/// <summary>
/// JUnit XML reporter — produces test results compatible with CI/CD platforms.
/// </summary>
public static class JUnitXmlReporter
{
    public static string Serialize(LayoutReport report, string formName = "Form")
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine($"<testsuite name=\"WinFormsLayoutInspector.{formName}\" tests=\"1\" failures=\"{(report.HasErrors || report.HasWarnings ? 1 : 0)}\" errors=\"0\" time=\"{(report.Issues.Count > 0 ? 0.001 : 0.0001):F6}\">");

        var tcName = $"{formName}_Check";
        if (report.IsPass)
        {
            sb.AppendLine($"  <testcase name=\"{tcName}\" classname=\"WinFormsLayoutInspector\" time=\"0.0001\"/>");
        }
        else
        {
            sb.AppendLine($"  <testcase name=\"{tcName}\" classname=\"WinFormsLayoutInspector\" time=\"0.0001\">");
            sb.AppendLine($"    <failure message=\"{Escape($"{report.TotalCount} layout issue(s) found")}\">");

            foreach (var issue in report.Issues)
            {
                sb.AppendLine($"      [{issue.RuleId}] {Escape(issue.Detail)}");
            }

            sb.AppendLine($"    </failure>");
            sb.AppendLine($"  </testcase>");
        }

        sb.AppendLine("</testsuite>");
        return sb.ToString();
    }

    public static void Save(LayoutReport report, string filePath, string formName = "Form")
    {
        var xml = Serialize(report, formName);
        File.WriteAllText(filePath, xml);
    }

    private static string Escape(string text)
    {
        return text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;").Replace("'", "&apos;");
    }
}
