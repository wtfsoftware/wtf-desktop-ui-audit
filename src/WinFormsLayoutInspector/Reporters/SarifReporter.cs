using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinFormsLayoutInspector.Reporters;

/// <summary>
/// SARIF reporter — serializes layout issues to Static Analysis Results Interchange Format.
/// Compatible with GitHub Code Scanning, Azure DevOps, GitLab.
/// </summary>
public static class SarifReporter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(LayoutReport report, string toolName = "WinFormsLayoutInspector", string version = "2.0.0")
    {
        var allRules = report.Issues.Select(i => new RuleDto
        {
            Id = i.RuleId,
            Name = i.RuleName,
            ShortDescription = new TextDto { Text = i.Detail.Length > 60 ? i.Detail[..60] + "..." : i.Detail },
            DefaultConfiguration = new ConfigurationDto
            {
                Level = i.Severity == Severity.Error ? "error" : i.Severity == Severity.Warning ? "warning" : "note"
            },
            FullDescription = new FullDescriptionDto { Text = i.Detail }
        }).DistinctBy(r => r.Id).ToList();

        var runs = new List<RunDto>
        {
            new()
            {
                Tool = new ToolDto
                {
                    Driver = new DriverDto
                    {
                        Name = toolName,
                        Version = version,
                        Rules = allRules
                    }
                },
                Results = report.Issues.Select((issue, idx) => new ResultDto
                {
                    RuleId = issue.RuleId,
                    Level = issue.Severity == Severity.Error ? "error" : issue.Severity == Severity.Warning ? "warning" : "note",
                    Message = new MessageDto { Text = $"{issue.RuleName}: {issue.Detail}" },
                    Locations = issue.FilePath != null ? new List<LocationDto>
                    {
                        new()
                        {
                            PhysicalLocation = new PhysicalLocationDto
                            {
                                ArtifactLocation = new ArtifactLocationDto { Uri = issue.FilePath },
                                Region = new RegionDto
                                {
                                    StartLine = issue.Line ?? 0,
                                    StartColumn = 1
                                }
                            }
                        }
                    } : null,
                    Annotations = issue.ControlName != null ? new List<AnnotationDto>
                    {
                        new() { Value = $"Control: {issue.ControlName} ({issue.ControlType})" }
                    } : null,
                    Kind = issue.RuleId.StartsWith("VIS", StringComparison.OrdinalIgnoreCase) ? "pass-through" : null,
                    Properties = issue.Region.HasValue ? new ResultPropertiesDto
                    {
                        Region = new RegionInfoDto
                        {
                            X = (int)issue.Region.Value.X,
                            Y = (int)issue.Region.Value.Y,
                            Width = (int)issue.Region.Value.Width,
                            Height = (int)issue.Region.Value.Height
                        }
                    } : null
                }).ToList()
            }
        };

        var sarif = new SarifDto
        {
            Version = "2.1.0",
            Schema = "https://json.schemastore.org/sarif-2.1.0.json",
            Runs = runs
        };

        return JsonSerializer.Serialize(sarif, Options);
    }

    public static void Save(LayoutReport report, string filePath, string toolName = "WinFormsLayoutInspector", string version = "2.0.0")
    {
        var json = Serialize(report, toolName, version);
        File.WriteAllText(filePath, json);
    }

    private sealed class SarifDto
    {
        [JsonPropertyName("$schema")]
        public string? Schema { get; set; }

        [JsonPropertyName("version")]
        public string Version { get; set; } = "2.1.0";

        [JsonPropertyName("runs")]
        public List<RunDto> Runs { get; set; } = new();
    }

    private sealed class RunDto
    {
        [JsonPropertyName("tool")]
        public ToolDto Tool { get; set; } = new();
        [JsonPropertyName("results")]
        public List<ResultDto> Results { get; set; } = new();
    }

    private sealed class ToolDto
    {
        [JsonPropertyName("driver")]
        public DriverDto Driver { get; set; } = new();
    }

    private sealed class DriverDto
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";
        [JsonPropertyName("version")]
        public string Version { get; set; } = "";
        [JsonPropertyName("rules")]
        public List<RuleDto> Rules { get; set; } = new();
    }

    private sealed class RuleDto
    {
        [JsonPropertyName("id")]
        public string Id { get; set; } = "";
        [JsonPropertyName("name")]
        public string Name { get; set; } = "";
        [JsonPropertyName("shortDescription")]
        public TextDto ShortDescription { get; set; } = new();
        [JsonPropertyName("fullDescription")]
        public FullDescriptionDto FullDescription { get; set; } = new();
        [JsonPropertyName("defaultConfiguration")]
        public ConfigurationDto DefaultConfiguration { get; set; } = new();
    }

    private sealed class ResultDto
    {
        [JsonPropertyName("ruleId")]
        public string RuleId { get; set; } = "";
        [JsonPropertyName("level")]
        public string Level { get; set; } = "";
        [JsonPropertyName("message")]
        public MessageDto Message { get; set; } = new();
        [JsonPropertyName("locations")]
        public List<LocationDto>? Locations { get; set; }
        [JsonPropertyName("annotations")]
        public List<AnnotationDto>? Annotations { get; set; }
        [JsonPropertyName("kind")]
        public string? Kind { get; set; }
        [JsonPropertyName("properties")]
        public ResultPropertiesDto? Properties { get; set; }
    }

    private sealed class LocationDto
    {
        [JsonPropertyName("physicalLocation")]
        public PhysicalLocationDto PhysicalLocation { get; set; } = new();
    }

    private sealed class PhysicalLocationDto
    {
        [JsonPropertyName("artifactLocation")]
        public ArtifactLocationDto? ArtifactLocation { get; set; }
        [JsonPropertyName("region")]
        public RegionDto? Region { get; set; }
    }

    private sealed class ArtifactLocationDto
    {
        [JsonPropertyName("uri")]
        public string? Uri { get; set; }
    }

    private sealed class RegionDto
    {
        [JsonPropertyName("startLine")]
        public int StartLine { get; set; }
        [JsonPropertyName("startColumn")]
        public int StartColumn { get; set; }
    }

    private sealed class MessageDto
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = "";
    }

    private sealed class TextDto
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = "";
    }

    private sealed class FullDescriptionDto
    {
        [JsonPropertyName("text")]
        public string Text { get; set; } = "";
    }

    private sealed class ConfigurationDto
    {
        [JsonPropertyName("level")]
        public string Level { get; set; } = "warning";
    }

    private sealed class AnnotationDto
    {
        [JsonPropertyName("value")]
        public string Value { get; set; } = "";
    }

    private sealed class ResultPropertiesDto
    {
        [JsonPropertyName("region")]
        public RegionInfoDto? Region { get; set; }
    }

    private sealed class RegionInfoDto
    {
        [JsonPropertyName("x")]
        public int X { get; set; }
        [JsonPropertyName("y")]
        public int Y { get; set; }
        [JsonPropertyName("width")]
        public int Width { get; set; }
        [JsonPropertyName("height")]
        public int Height { get; set; }
    }
}
