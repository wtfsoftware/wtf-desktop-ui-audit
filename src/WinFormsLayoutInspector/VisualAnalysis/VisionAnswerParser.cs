using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// Parses natural language responses from the vision model into structured issues.
/// Also parses structured JSON bounding-box responses from grounding backends.
/// </summary>
public static class VisionAnswerParser
{
    private static readonly string[] _positivePatterns =
    {
        "overlapping", "overlap", "overlaps",
        "cut off", "cut-off", "clipped", "cropped",
        "misaligned", "not aligned",
        "wrong color", "incorrect color", "bad color",
        "empty", "blank", "missing",
        "not balanced", "unbalanced", "sparse",
        "poor quality", "low quality", "bad layout",
        "severe", "serious", "major", "critical"
    };

    private static readonly string[] _negativePatterns =
    {
        "looks good", "looks fine", "looks great",
        "no overlapping", "no overlap", "no clipping",
        "well aligned", "properly aligned",
        "no issues", "no problems", "everything looks",
        "good quality", "high quality", "nice layout"
    };

    /// <summary>
    /// Parse a vision model answer into visual issues.
    /// If the answer contains JSON bounding-box arrays, they are returned
    /// as VisionAnalysisResult with Elements. Otherwise, text keywords are matched.
    /// </summary>
    public static List<VisualIssue> ParseAnswer(string answer, string question, VisualContext? context = null)
    {
        var issues = new List<VisualIssue>();
        if (string.IsNullOrWhiteSpace(answer))
            return issues;

        // Try to parse as JSON bounding boxes first
        var boxResult = TryParseJsonBoxes(answer);
        if (boxResult != null)
        {
            // Bounding boxes were found — create issues from them
            issues.AddRange(VisualIssue.FromVisionBoxes(boxResult, context));
            return issues;
        }

        // Structured issue list from our prompt: {"issues":[{type,controls,severity,detail}]}
        var structured = TryParseStructuredIssues(answer, question);
        if (structured != null)
            return structured;

        var normalizedAnswer = answer.ToLowerInvariant().Trim();

        // Check for explicit quality rating (1-10 scale)
        var ratingMatch = Regex.Match(normalizedAnswer, @"(\d{1,2})\s*\/?\s*10");
        if (ratingMatch.Success)
        {
            if (int.TryParse(ratingMatch.Groups[1].Value, out var rating))
            {
                var meta = new Dictionary<string, object?> { { "qualityRating", rating }, { "rawAnswer", answer }, { "question", question } };
                issues.Add(VisualIssue.CreateWithMetadata(
                    ruleId: "VIS007",
                    ruleName: "VisionLayoutQuality",
                    severity: rating <= 3 ? Severity.Error : rating <= 6 ? Severity.Warning : Severity.Info,
                    detail: $"Vision model rated layout quality {rating}/10. Question: {question}. Answer: {answer}",
                    metadata: meta));
                return issues;
            }
        }

        // Check for positive issues
        bool hasIssues = _positivePatterns.Any(p => normalizedAnswer.Contains(p))
                      && !_negativePatterns.Any(p => normalizedAnswer.Contains(p));

        if (hasIssues)
        {
            var severity = DetermineSeverity(answer);
            issues.Add(VisualIssue.Create(
                ruleId: "VIS007",
                ruleName: "VisionIssue",
                severity: severity,
                detail: $"Vision model detected: {answer}. Question asked: {question}",
                fixSuggestion: "Review the visual issues identified by the vision model and fix the reported problems."));
        }

        return issues;
    }

    /// <summary>
    /// Try to parse the answer as JSON bounding boxes.
    /// Returns null if the answer does not look like a JSON array/object of boxes.
    /// </summary>
    private static VisionAnalysisResult? TryParseJsonBoxes(string answer)
    {
        var trimmed = answer.Trim();

        // Quick check: does it look like JSON?
        if (!trimmed.StartsWith('[') && !trimmed.StartsWith('{'))
            return null;

        // Does it contain box-like fields?
        if (!trimmed.Contains("x1") && !trimmed.Contains("xmin") && !trimmed.Contains("left"))
            return null;

        var result = VisionAnalysisResult.ParseBoxesFromJson(trimmed);
        return result.HasGrounding ? result : null;
    }

    /// <summary>
    /// Try to parse {"issues":[{"type":...,"controls":[...],"severity":...,"detail":...}]}
    /// (possibly wrapped in a ```json fence) into typed issues.
    /// Returns null when the answer is not that shape, so callers fall back to text heuristics;
    /// returns an empty list when the model explicitly reported no issues.
    /// </summary>
    private static List<VisualIssue>? TryParseStructuredIssues(string answer, string question)
    {
        var trimmed = answer.Trim();
        if (trimmed.StartsWith("```"))
        {
            var start = trimmed.IndexOf('{');
            var end = trimmed.LastIndexOf('}');
            if (start < 0 || end <= start)
                return null;
            trimmed = trimmed[start..(end + 1)];
        }
        if (!trimmed.StartsWith('{') || !trimmed.Contains("\"issues\""))
            return null;

        try
        {
            using var doc = JsonDocument.Parse(trimmed);
            if (!doc.RootElement.TryGetProperty("issues", out var issuesEl) ||
                issuesEl.ValueKind != JsonValueKind.Array)
                return null;

            var issues = new List<VisualIssue>();
            foreach (var item in issuesEl.EnumerateArray())
            {
                var type = GetStr(item, "type") ?? "issue";
                var detail = GetStr(item, "detail");
                var severity = (GetStr(item, "severity")?.ToLowerInvariant()) switch
                {
                    "error" or "critical" or "high" => Severity.Error,
                    "info" or "low" => Severity.Info,
                    _ => Severity.Warning,
                };
                var controls = item.TryGetProperty("controls", out var c) && c.ValueKind == JsonValueKind.Array
                    ? c.EnumerateArray().Select(e => e.GetString()).Where(n => !string.IsNullOrEmpty(n)).ToList()
                    : new List<string?>();

                var issue = VisualIssue.Create(
                    ruleId: "VIS007",
                    ruleName: "Vision" + char.ToUpperInvariant(type[0]) + type[1..],
                    severity: severity,
                    detail: detail ?? $"Vision model reported a {type} issue.",
                    controlName: controls.Count > 0 ? string.Join(", ", controls) : null,
                    fixSuggestion: "Review the visual issue identified by the vision model.");
                issue.Metadata["question"] = question;
                issue.Metadata["visionType"] = type;
                issues.Add(issue);
            }
            return issues;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? GetStr(JsonElement item, string property) =>
        item.TryGetProperty(property, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    /// <summary>
    /// Parse multiple answers from a batch of questions.
    /// </summary>
    public static List<VisualIssue> ParseAnswers(IEnumerable<(string Question, string Answer)> qaPairs, VisualContext? context = null)
    {
        var allIssues = new List<VisualIssue>();
        foreach (var (question, answer) in qaPairs)
        {
            var issues = ParseAnswer(answer, question, context);
            allIssues.AddRange(issues);
        }
        return allIssues;
    }

    private static Severity DetermineSeverity(string answer)
    {
        var normalized = answer.ToLowerInvariant();

        if (normalized.Contains("critical") || normalized.Contains("severe") ||
            normalized.Contains("serious") || normalized.Contains("major"))
            return Severity.Error;

        if (normalized.Contains("overlapping") || normalized.Contains("overlaps") ||
            normalized.Contains("cut off") || normalized.Contains("clipped") ||
            normalized.Contains("missing"))
            return Severity.Warning;

        return Severity.Info;
    }
}
