using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace WinFormsLayoutInspector.VisualAnalysis;

public static class VisionQaJsonParser
{
    private static readonly Dictionary<string, string> _typeToRuleId = new()
    {
        { "overlap", "VIS007" },
        { "clipping", "VIS007" },
        { "misalignment", "VIS007" },
        { "color_contrast", "VIS007" },
        { "accessibility", "VIS007" }
    };

    private static readonly Dictionary<string, Severity> _severityMap = new()
    {
        { "error", Severity.Error },
        { "warning", Severity.Warning },
        { "info", Severity.Info }
    };

    public static List<VisualIssue> ParseIssues(string json, VisualContext? context = null)
    {
        var issues = new List<VisualIssue>();
        if (string.IsNullOrWhiteSpace(json))
            return issues;

        var trimmed = json.Trim();
        if (!trimmed.StartsWith("{"))
            return issues;

        try
        {
            using var doc = JsonDocument.Parse(trimmed);
            var root = doc.RootElement;

            if (!root.TryGetProperty("issues", out JsonElement issuesArray)
                || issuesArray.ValueKind != JsonValueKind.Array)
            {
                return issues;
            }

            foreach (var issueEl in issuesArray.EnumerateArray())
            {
                var type = issueEl.TryGetStringProperty("type") ?? "unknown";
                var severityStr = issueEl.TryGetStringProperty("severity") ?? "warning";
                var detail = issueEl.TryGetStringProperty("detail") ?? string.Empty;
                var controls = issueEl.TryGetStringArrayProperty("controls") ?? Array.Empty<string>();

                if (!_typeToRuleId.TryGetValue(type, out var ruleId))
                    ruleId = "VIS007";

                if (!_severityMap.TryGetValue(severityStr.ToLowerInvariant(), out var severity))
                    severity = Severity.Warning;

                string? controlName = null;
                string? controlType = null;
                if (controls.Length > 0 && context != null)
                {
                    var ctrl = context.FindControlByName(controls[0]);
                    if (ctrl != null)
                    {
                        controlName = ctrl.Name;
                        controlType = ctrl.Type;
                    }
                }

                var visualIssue = VisualIssue.Create(
                    ruleId: ruleId,
                    ruleName: $"Vision{System.Globalization.CultureInfo.CurrentCulture.TextInfo.ToTitleCase(type)}",
                    severity: severity,
                    detail: string.IsNullOrWhiteSpace(detail)
                        ? $"Vision detected {type} issue on {string.Join(", ", controls)}"
                        : detail,
                    controlName: controlName,
                    controlType: controlType,
                    fixSuggestion: "Review the visual issues identified by the vision model and fix the reported problems.");

                visualIssue.Metadata["type"] = type;
                visualIssue.Metadata["controls"] = controls;
                issues.Add(visualIssue);
            }
        }
        catch
        {
            // Return empty — caller handles gracefully
        }

        return issues;
    }
}

internal static class JsonElementExtensions
{
    public static string? TryGetStringProperty(this JsonElement el, string name)
    {
        if (el.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.String)
            return prop.GetString();
        return null;
    }

    public static string[] TryGetStringArrayProperty(this JsonElement el, string name)
    {
        if (el.TryGetProperty(name, out var prop) && prop.ValueKind == JsonValueKind.Array)
            return prop.EnumerateArray().Select(p => p.GetString() ?? "").ToArray();
        return Array.Empty<string>();
    }
}
