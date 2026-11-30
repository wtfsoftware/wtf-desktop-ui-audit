using System.Text.Json;
using System.Text.Json.Serialization;

namespace Wtf.DesktopUiAudit.Reporters;

/// <summary>
/// JSON reporter — serializes a layout report to JSON for CI/CD consumption.
/// </summary>
public static class JsonReporter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(LayoutReport report, string formName = "", string? baselinePath = null)
    {
        var dto = new ReportDto
        {
            FormName = formName,
            TotalCount = report.TotalCount,
            ErrorCount = report.ErrorCount,
            WarningCount = report.WarningCount,
            InfoCount = report.InfoCount,
            IsPass = report.IsPass,
            ControlCount = report.Controls.Count,
            Issues = report.Issues.Select(i => new IssueDto
            {
                RuleId = i.RuleId,
                RuleName = i.RuleName,
                Severity = i.Severity.ToString().ToLowerInvariant(),
                FilePath = i.FilePath,
                Line = i.Line,
                ControlName = i.ControlName,
                ControlType = i.ControlType,
                Detail = i.Detail,
                FixSuggestion = i.FixSuggestion,
                Region = i.Region.HasValue ? new RectDto
                {
                    X = i.Region.Value.X,
                    Y = i.Region.Value.Y,
                    Width = i.Region.Value.Width,
                    Height = i.Region.Value.Height
                } : null
            }).ToList(),
            Controls = report.Controls.Select(c => new ControlDto
            {
                Name = c.Name,
                Type = c.Type,
                Bounds = new RectDto
                {
                    X = c.Bounds.X,
                    Y = c.Bounds.Y,
                    Width = c.Bounds.Width,
                    Height = c.Bounds.Height
                },
                Dock = c.Dock.ToString(),
                Anchor = c.Anchor.ToString(),
                AutoSize = c.AutoSize,
                Visible = c.Visible,
                Depth = c.Depth,
                ParentName = c.ParentName,
                ParentType = c.ParentType,
                Text = c.Text,
                FontSize = c.FontSize,
                AccessibleName = c.AccessibleName,
                AccessibleDescription = c.AccessibleDescription,
                TabStop = c.TabStop,
                TabIndex = c.TabIndex,
                FontFamily = c.FontFamily,
                Enabled = c.Enabled,
                MarginLeft = c.MarginLeft,
                MarginTop = c.MarginTop,
                MarginRight = c.MarginRight,
                MarginBottom = c.MarginBottom
            }).ToList()
        };

        // Include visual analysis section if VIS* issues exist
        var visualIssues = report.Issues.Where(i => i.RuleId.StartsWith("VIS", StringComparison.OrdinalIgnoreCase)).ToList();
        if (visualIssues.Count > 0)
        {
            dto.VisualAnalysis = new VisualAnalysisDto
            {
                Enabled = true,
                IssueCount = visualIssues.Count,
                ErrorCount = visualIssues.Count(i => i.Severity == Severity.Error),
                WarningCount = visualIssues.Count(i => i.Severity == Severity.Warning),
                InfoCount = visualIssues.Count(i => i.Severity == Severity.Info),
                Issues = visualIssues.Select(vi => new VisualIssueDto
                {
                    RuleId = vi.RuleId,
                    RuleName = vi.RuleName,
                    Severity = vi.Severity.ToString().ToLowerInvariant(),
                    Detail = vi.Detail,
                    ControlName = vi.ControlName,
                    ControlType = vi.ControlType,
                    Region = vi.Region.HasValue ? new RectDto
                    {
                        X = vi.Region.Value.X,
                        Y = vi.Region.Value.Y,
                        Width = vi.Region.Value.Width,
                        Height = vi.Region.Value.Height
                    } : null,
                    FixSuggestion = vi.FixSuggestion
                }).ToList()
            };
        }

        // Additive agent-contract v1 block (contract/agent-contract-v1.schema.json): one
        // normalized finding shape across both wtfsoftware gates; native fields stay above.
        dto.Contract = Contract.AgentContract.Build(report, report.IsPass ? "pass" : "fail", baselinePath);

        return JsonSerializer.Serialize(dto, Options);
    }

    public static void Save(LayoutReport report, string filePath, string formName = "", string? baselinePath = null)
    {
        var json = Serialize(report, formName, baselinePath);
        File.WriteAllText(filePath, json);
    }

    public static LayoutReport Parse(string json)
    {
        var dto = JsonSerializer.Deserialize<ReportDto>(json) ?? throw new InvalidOperationException("Invalid JSON");
        var issues = dto.Issues.Select(i => new LayoutIssue
        {
            RuleId = i.RuleId ?? "",
            RuleName = i.RuleName ?? "",
            Severity = System.Enum.TryParse(i.Severity, true, out Severity sev) ? sev : Severity.Info,
            FilePath = i.FilePath,
            Line = i.Line,
            ControlName = i.ControlName,
            ControlType = i.ControlType,
            Detail = i.Detail ?? "",
            FixSuggestion = i.FixSuggestion,
            Region = i.Region != null ? new Wtf.DesktopUiAudit.Rect(i.Region.X, i.Region.Y, i.Region.Width, i.Region.Height) : null
        }).ToList();
        var controls = dto.Controls.Select(c => new ControlRect(
            c.Name ?? "",
            c.Type ?? "",
            new System.Drawing.Rectangle(c.Bounds.X, c.Bounds.Y, c.Bounds.Width, c.Bounds.Height),
            new System.Drawing.Point(c.Bounds.X, c.Bounds.Y),
            new System.Drawing.Size(c.Bounds.Width, c.Bounds.Height),
            Enum.TryParse<DockStyle>(c.Dock, true, out var dock) ? dock : DockStyle.None,
            Enum.TryParse<AnchorStyles>(c.Anchor, true, out var anchor) ? anchor : AnchorStyles.Top | AnchorStyles.Left,
            c.AutoSize,
            new System.Windows.Forms.Padding(),
            0, 0, 0, 0,
            c.Visible,
            true,
            c.ParentName,
            null,
            c.Depth,
            fontSize: c.FontSize)).ToList();
        return new LayoutReport(issues, controls);
    }

    private sealed class ReportDto
    {
        [JsonPropertyName("tool")]
        public string Tool { get; set; } = ToolInfo.Name;
        [JsonPropertyName("toolVersion")]
        public string ToolVersion { get; set; } = ToolInfo.Version;
        [JsonPropertyName("formName")]
        public string? FormName { get; set; }
        [JsonPropertyName("totalCount")]
        public int TotalCount { get; set; }
        [JsonPropertyName("errorCount")]
        public int ErrorCount { get; set; }
        [JsonPropertyName("warningCount")]
        public int WarningCount { get; set; }
        [JsonPropertyName("infoCount")]
        public int InfoCount { get; set; }
        [JsonPropertyName("isPass")]
        public bool IsPass { get; set; }
        [JsonPropertyName("controlCount")]
        public int ControlCount { get; set; }
        [JsonPropertyName("issues")]
        public List<IssueDto> Issues { get; set; } = new();
        [JsonPropertyName("controls")]
        public List<ControlDto> Controls { get; set; } = new();
        [JsonPropertyName("visualAnalysis")]
        public VisualAnalysisDto? VisualAnalysis { get; set; }
        [JsonPropertyName("contract")]
        public System.Text.Json.Nodes.JsonNode? Contract { get; set; }
    }

    private sealed class IssueDto
    {
        [JsonPropertyName("ruleId")]
        public string? RuleId { get; set; }
        [JsonPropertyName("ruleName")]
        public string? RuleName { get; set; }
        [JsonPropertyName("severity")]
        public string? Severity { get; set; }
        [JsonPropertyName("filePath")]
        public string? FilePath { get; set; }
        [JsonPropertyName("line")]
        public int? Line { get; set; }
        [JsonPropertyName("controlName")]
        public string? ControlName { get; set; }
        [JsonPropertyName("controlType")]
        public string? ControlType { get; set; }
        [JsonPropertyName("detail")]
        public string? Detail { get; set; }
        [JsonPropertyName("fixSuggestion")]
        public string? FixSuggestion { get; set; }
        [JsonPropertyName("region")]
        public RectDto? Region { get; set; }
    }

    private sealed class ControlDto
    {
        [JsonPropertyName("name")]
        public string? Name { get; set; }
        [JsonPropertyName("type")]
        public string? Type { get; set; }
        [JsonPropertyName("bounds")]
        public RectDto Bounds { get; set; }
        [JsonPropertyName("dock")]
        public string? Dock { get; set; }
        [JsonPropertyName("anchor")]
        public string? Anchor { get; set; }
        [JsonPropertyName("autoSize")]
        public bool AutoSize { get; set; }
        [JsonPropertyName("visible")]
        public bool Visible { get; set; }
        [JsonPropertyName("depth")]
        public int Depth { get; set; }
        [JsonPropertyName("parentName")]
        public string? ParentName { get; set; }
        [JsonPropertyName("parentType")]
        public string? ParentType { get; set; }
        [JsonPropertyName("text")]
        public string? Text { get; set; }
        [JsonPropertyName("fontSize")]
        public float FontSize { get; set; }
        [JsonPropertyName("accessibleName")]
        public string? AccessibleName { get; set; }
        [JsonPropertyName("accessibleDescription")]
        public string? AccessibleDescription { get; set; }
        [JsonPropertyName("tabStop")]
        public bool TabStop { get; set; }
        [JsonPropertyName("tabIndex")]
        public int TabIndex { get; set; }
        [JsonPropertyName("fontFamily")]
        public string? FontFamily { get; set; }
        [JsonPropertyName("enabled")]
        public bool Enabled { get; set; }
        [JsonPropertyName("marginLeft")]
        public int MarginLeft { get; set; }
        [JsonPropertyName("marginTop")]
        public int MarginTop { get; set; }
        [JsonPropertyName("marginRight")]
        public int MarginRight { get; set; }
        [JsonPropertyName("marginBottom")]
        public int MarginBottom { get; set; }
    }

    private sealed class RectDto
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

    private sealed class VisualAnalysisDto
    {
        [JsonPropertyName("enabled")]
        public bool Enabled { get; set; }
        [JsonPropertyName("issueCount")]
        public int IssueCount { get; set; }
        [JsonPropertyName("errorCount")]
        public int ErrorCount { get; set; }
        [JsonPropertyName("warningCount")]
        public int WarningCount { get; set; }
        [JsonPropertyName("infoCount")]
        public int InfoCount { get; set; }
        [JsonPropertyName("issues")]
        public List<VisualIssueDto> Issues { get; set; } = new();
    }

    private sealed class VisualIssueDto
    {
        [JsonPropertyName("ruleId")]
        public string? RuleId { get; set; }
        [JsonPropertyName("ruleName")]
        public string? RuleName { get; set; }
        [JsonPropertyName("severity")]
        public string? Severity { get; set; }
        [JsonPropertyName("detail")]
        public string? Detail { get; set; }
        [JsonPropertyName("controlName")]
        public string? ControlName { get; set; }
        [JsonPropertyName("controlType")]
        public string? ControlType { get; set; }
        [JsonPropertyName("region")]
        public RectDto? Region { get; set; }
        [JsonPropertyName("fixSuggestion")]
        public string? FixSuggestion { get; set; }
    }
}
