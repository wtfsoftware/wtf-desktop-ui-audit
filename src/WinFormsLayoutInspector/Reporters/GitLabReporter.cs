using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinFormsLayoutInspector.Reporters;

/// <summary>
/// GitLab reporter — outputs MR-level annotations for GitLab CI/CD pipeline reports.
/// Generates a .gitlab-ci.yml-compatible CI JSON report.
/// </summary>
public static class GitLabReporter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(LayoutReport report, string toolName = "WinFormsLayoutInspector", string version = "2.0.0")
    {
        var issues = new List<GitLabIssueDto>();

        foreach (var issue in report.Issues)
        {
            var severity = MapSeverity(issue.Severity);
            var fingerprint = $"{issue.RuleId}_{issue.ControlName}_{issue.FilePath ?? "unknown"}_{issue.Region?.X}_{issue.Region?.Y}";

            var dto = new GitLabIssueDto
            {
                Description = $"{issue.RuleId}: {issue.Detail}",
                Severity = severity,
                Fingerprint = fingerprint,
                Location = new GitLabLocationDto
                {
                    Path = issue.FilePath ?? "unknown.cs",
                    Line = issue.Line ?? 0
                }
            };

            if (issue.ControlName != null)
            {
                dto.Description += $" | Control: {issue.ControlName} ({issue.ControlType})";
            }

            if (issue.Region.HasValue)
            {
                var r = issue.Region.Value;
                dto.Description += $" | Region: [{r.X},{r.Y},{r.Width}x{r.Height}]";
            }

            issues.Add(dto);
        }

        var result = new GitLabReportDto
        {
            Version = "1.0",
            Tools = new GitLabToolDto
            {
                Name = toolName,
                Version = version
            },
            Issues = issues
        };

        return JsonSerializer.Serialize(result, Options);
    }

    public static void Save(LayoutReport report, string filePath, string toolName = "WinFormsLayoutInspector", string version = "2.0.0")
    {
        var json = Serialize(report, toolName, version);
        File.WriteAllText(filePath, json);
    }

    public static void Report(LayoutReport report, string formName = "Form")
    {
        Console.WriteLine(Serialize(report, "WinFormsLayoutInspector", "2.0.0"));
    }

    private static string MapSeverity(Severity severity)
    {
        return severity switch
        {
            Severity.Error => "critical",
            Severity.Warning => "minor",
            _ => "info"
        };
    }

    private sealed class GitLabReportDto
    {
        [JsonPropertyName("version")]
        public string Version { get; set; } = "1.0";

        [JsonPropertyName("tools")]
        public GitLabToolDto Tools { get; set; } = new();

        [JsonPropertyName("issues")]
        public List<GitLabIssueDto> Issues { get; set; } = new();
    }

    private sealed class GitLabToolDto
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";

        [JsonPropertyName("url")]
        public string? Url { get; set; } = "https://github.com/ProxyBridgeApp/WinFormsLayoutInspector";

        [JsonPropertyName("version")]
        public string Version { get; set; } = "";
    }

    private sealed class GitLabIssueDto
    {
        [JsonPropertyName("description")]
        public string Description { get; set; } = "";

        [JsonPropertyName("severity")]
        public string Severity { get; set; } = "minor";

        [JsonPropertyName("fingerprint")]
        public string Fingerprint { get; set; } = "";

        [JsonPropertyName("location")]
        public GitLabLocationDto Location { get; set; } = new();
    }

    private sealed class GitLabLocationDto
    {
        [JsonPropertyName("path")]
        public string Path { get; set; } = "";

        [JsonPropertyName("line")]
        public int Line { get; set; }
    }
}
