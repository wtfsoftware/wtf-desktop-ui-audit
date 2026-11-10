using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace LayoutGuard.VisualAnalysis;

/// <summary>
/// Drops vision findings that the measured control geometry provably refutes.
/// Local VLMs hallucinate spatial relations — every model tested reported buttons
/// 70 px apart as an "overlap", independent of quantization or image-token budget
/// (docs/PROOF-POINTS.md) — so a claim that contradicts the walked control tree is
/// noise, not a lead. Only disprovable claims (overlap/clipping with all named
/// controls resolved) are dropped; everything geometry cannot judge (misalignment,
/// contrast, accessibility, unresolvable names) is kept.
/// </summary>
public static class VisionFindingVerifier
{
    public static List<VisualIssue> Verify(IEnumerable<VisualIssue> issues, VisualContext context)
        => Verify(issues, context, out _);

    public static List<VisualIssue> Verify(IEnumerable<VisualIssue> issues, VisualContext context,
        out List<VisualIssue> refuted)
    {
        var kept = new List<VisualIssue>();
        refuted = new List<VisualIssue>();
        foreach (var issue in issues)
        {
            if (IsRefuted(issue, context))
                refuted.Add(issue);
            else
                kept.Add(issue);
        }
        return kept;
    }

    private static bool IsRefuted(VisualIssue issue, VisualContext context)
    {
        var type = TypeOf(issue);
        return type switch
        {
            "overlap" => OverlapRefuted(issue, context),
            "clipping" => ClippingRefuted(issue, context),
            _ => false,
        };
    }

    private static string TypeOf(VisualIssue issue)
    {
        // structured path (VisionAnswerParser) writes "visionType"; the QA parser writes "type"
        if (issue.Metadata.TryGetValue("visionType", out var vt) && vt is string s1)
            return s1.ToLowerInvariant();
        if (issue.Metadata.TryGetValue("type", out var t) && t is string s2)
            return s2.ToLowerInvariant();
        return "";
    }

    /// <summary>
    /// Model control names may be control names ("btnSave"), visible text ("Save") or
    /// accessible names. Any single unresolved name makes the claim unjudgable — return
    /// empty so callers keep the finding.
    /// </summary>
    private static List<ControlRect> ResolveControls(VisualIssue issue, VisualContext context)
    {
        var names = new List<string>();
        if (issue.Metadata.TryGetValue("controls", out var c) && c is string[] arr)
            names.AddRange(arr.Where(n => !string.IsNullOrWhiteSpace(n)));
        else if (!string.IsNullOrWhiteSpace(issue.ControlName))
            names.AddRange(issue.ControlName.Split(',',
                StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

        var resolved = new List<ControlRect>();
        foreach (var name in names.Select(n => n.Trim()))
        {
            var ctrl = context.Controls.FirstOrDefault(c => c.Visible &&
                (string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)
                 || string.Equals(c.Text, name, StringComparison.OrdinalIgnoreCase)
                 || string.Equals(c.AccessibleName, name, StringComparison.OrdinalIgnoreCase)));
            if (ctrl == null)
                return new List<ControlRect>();
            resolved.Add(ctrl);
        }
        return resolved;
    }

    private static bool OverlapRefuted(VisualIssue issue, VisualContext context)
    {
        var controls = ResolveControls(issue, context);
        if (controls.Count < 2)
            return false;
        foreach (var a in controls)
            foreach (var b in controls)
            {
                if (ReferenceEquals(a, b))
                    continue;
                var ix = Rectangle.Intersect(a.AbsoluteBounds, b.AbsoluteBounds);
                if (!ix.IsEmpty && ix.Width > 0 && ix.Height > 0)
                    return false; // some pair does overlap — the claim stands
            }
        return true; // claimed overlap, measured rectangles pairwise disjoint (touching edges excluded)
    }

    private static bool ClippingRefuted(VisualIssue issue, VisualContext context)
    {
        var controls = ResolveControls(issue, context);
        if (controls.Count == 0)
            return false;
        foreach (var ctrl in controls)
        {
            if (string.IsNullOrEmpty(ctrl.ParentName))
                return false; // parent unknown — containment unprovable
            var parent = context.Controls.FirstOrDefault(p =>
                string.Equals(p.Name, ctrl.ParentName, StringComparison.OrdinalIgnoreCase));
            if (parent == null)
                return false;
            if (!parent.AbsoluteBounds.Contains(ctrl.AbsoluteBounds))
                return false; // genuinely outside its parent — the claim stands
        }
        return true; // every named control sits fully inside its parent
    }
}
