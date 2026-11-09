using System.Collections.Generic;
using System.Linq;

namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// A visual issue detected by screenshot analysis.
/// Similar to LayoutIssue but tied to visual/screenshot analysis rather than control tree.
/// </summary>
public sealed class VisualIssue
{
    public string RuleId { get; internal set; } = "";
    public string RuleName { get; internal set; } = "";
    public Severity Severity { get; internal set; }
    public string Detail { get; internal set; } = "";
    public string? ControlName { get; internal set; }
    public string? ControlType { get; internal set; }
    public WinFormsLayoutInspector.Rect? Region { get; internal set; }
    public string? FixSuggestion { get; internal set; }
    public Dictionary<string, object?> Metadata { get; internal set; } = new();

    public VisualIssue() { }

    public static VisualIssue Create(
        string ruleId,
        string ruleName,
        Severity severity,
        string detail,
        string? controlName = null,
        string? controlType = null,
        WinFormsLayoutInspector.Rect? region = null,
        string? fixSuggestion = null)
    {
        return new VisualIssue
        {
            RuleId = ruleId,
            RuleName = ruleName,
            Severity = severity,
            Detail = detail,
            ControlName = controlName,
            ControlType = controlType,
            Region = region,
            FixSuggestion = fixSuggestion
        };
    }

    public static VisualIssue CreateWithMetadata(
        string ruleId,
        string ruleName,
        Severity severity,
        string detail,
        Dictionary<string, object?> metadata)
    {
        return new VisualIssue
        {
            RuleId = ruleId,
            RuleName = ruleName,
            Severity = severity,
            Detail = detail,
            Metadata = metadata
        };
    }

    /// <summary>
    /// Convert grounding bounding boxes from VisionAnalysisResult into VisualIssues.
    /// Matches boxes to known controls by center-point overlap when possible.
    /// </summary>
    public static List<VisualIssue> FromVisionBoxes(VisionAnalysisResult boxResult, VisualContext? context = null)
    {
        var issues = new List<VisualIssue>();
        if (boxResult == null || boxResult.Elements.Count == 0)
            return issues;

        foreach (var el in boxResult.Elements)
        {
            var width = el.X2 - el.X1;
            var height = el.Y2 - el.Y1;
            if (width <= 0 || height <= 0)
                continue;

            string? controlName = null;
            string? controlType = null;
            if (context != null)
            {
                var matched = FindMatchingControl(el, context);
                if (matched != null)
                {
                    (controlName, controlType) = matched.Value;
                }
            }

            var issue = VisualIssue.Create(
                ruleId: "VIS008",
                ruleName: "VisionDetectedElement",
                severity: el.Confidence > 0.5 ? Severity.Info : Severity.Warning,
                detail: $"Vision model detected {el.Label} at [{el.X1},{el.Y1},{el.X2},{el.Y2}] (confidence: {el.Confidence:F2}).",
                controlName: controlName,
                controlType: controlType,
                region: new WinFormsLayoutInspector.Rect(el.X1, el.Y1, width, height),
                fixSuggestion: null);

            if (el.Confidence > 0)
            {
                issue.Metadata["label"] = el.Label;
                issue.Metadata["confidence"] = el.Confidence;
            }

            issues.Add(issue);
        }

        return issues;
    }

    private static (string Name, string Type)? FindMatchingControl(UiElement box, VisualContext context)
    {
        foreach (var ctrl in context.Controls)
        {
            if (!ctrl.Visible)
                continue;

            var ctrlRect = new WinFormsLayoutInspector.Rect(ctrl.Bounds.X, ctrl.Bounds.Y, ctrl.Bounds.Width, ctrl.Bounds.Height);
            var elRect = new WinFormsLayoutInspector.Rect(box.X1, box.Y1, box.X2 - box.X1, box.Y2 - box.Y1);

            if (ctrlRect.X <= box.XCenter && box.XCenter < ctrlRect.X + ctrlRect.Width &&
                ctrlRect.Y <= box.YCenter && box.YCenter < ctrlRect.Y + ctrlRect.Height)
                return (ctrl.Name, ctrl.GetType().Name);

            var ix1 = Math.Max(ctrlRect.X, elRect.X);
            var iy1 = Math.Max(ctrlRect.Y, elRect.Y);
            var ix2 = Math.Min(ctrlRect.X + ctrlRect.Width, elRect.X + elRect.Width);
            var iy2 = Math.Min(ctrlRect.Y + ctrlRect.Height, elRect.Y + elRect.Height);
            var interW = Math.Max(0, ix2 - ix1);
            var interH = Math.Max(0, iy2 - iy1);
            var elArea = elRect.Width * elRect.Height;
            if (interW * interH > elArea * 0.5f)
                return (ctrl.Name, ctrl.GetType().Name);
        }

        return null;
    }
}
