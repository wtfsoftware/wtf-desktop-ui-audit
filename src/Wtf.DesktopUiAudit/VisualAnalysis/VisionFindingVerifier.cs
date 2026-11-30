using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Wtf.DesktopUiAudit.VisualAnalysis;

/// <summary>
/// Drops vision findings that the measured control geometry provably refutes.
/// Local VLMs hallucinate spatial relations — every model tested reported buttons
/// 70 px apart as an "overlap", independent of quantization or image-token budget
/// (docs/PROOF-POINTS.md) — so a claim that contradicts the walked control tree is
/// noise, not a lead. Dropped: claims the rectangles refute, and claims naming a
/// participant no visible control can match — resolution is case-insensitive and
/// token-based (camelCase/digit splits over Name/Text/AccessibleName/Type), so
/// descriptive references like "the save button" still resolve to real controls.
/// Safe to be strict here: the visual pass runs only on geometry-clean variants,
/// so a real overlap or clipping is already reported by L001/L002 — any unverifiable
/// spatial claim from the model is noise by construction. Types geometry cannot
/// judge (misalignment, contrast, accessibility) are kept.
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
    /// Returns null when the issue names no controls (prose/general claim — unjudgable).
    /// Otherwise one candidate list per named control: exact match on Name/Text/
    /// AccessibleName first, then any-token match; an empty list means nothing on the
    /// form can be that control.
    /// </summary>
    private static List<List<ControlRect>>? ResolveCandidates(VisualIssue issue, VisualContext context)
    {
        var names = new List<string>();
        if (issue.Metadata.TryGetValue("controls", out var c) && c is string[] arr)
            names.AddRange(arr.Where(n => !string.IsNullOrWhiteSpace(n)));
        else if (!string.IsNullOrWhiteSpace(issue.ControlName))
            names.AddRange(issue.ControlName.Split(',',
                StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));
        if (names.Count == 0)
            return null;

        var visible = context.Controls.Where(ctrl => ctrl.Visible).ToList();
        return names.Select(n => n.Trim()).Select(name =>
        {
            var exact = visible.Where(ctrl =>
                Eq(name, ctrl.Name) || Eq(name, ctrl.Text) || Eq(name, ctrl.AccessibleName)).ToList();
            if (exact.Count > 0)
                return exact;
            var refTokens = Tokenize(name);
            return visible.Where(ctrl =>
                SharesToken(refTokens, ctrl.Name) || SharesToken(refTokens, ctrl.Text)
                || SharesToken(refTokens, ctrl.AccessibleName) || SharesToken(refTokens, ctrl.Type)).ToList();
        }).ToList();
    }

    private static bool Eq(string a, string? b) =>
        b != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static bool SharesToken(HashSet<string> tokens, string? s) =>
        Tokenize(s).Overlaps(tokens);

    /// <summary>"TextBox1" -> {text, box}: split at camelCase and digit boundaries, drop
    /// digit-only and letter-less tokens, lowercase.</summary>
    private static HashSet<string> Tokenize(string? s)
    {
        if (string.IsNullOrEmpty(s))
            return new HashSet<string>();
        var chars = new List<char>(s!.Length + 8);
        for (var i = 0; i < s.Length; i++)
        {
            var ch = s[i];
            if (i > 0 && ((char.IsUpper(ch) && !char.IsUpper(s[i - 1]))
                          || (char.IsDigit(ch) && !char.IsDigit(s[i - 1]))))
                chars.Add(' ');
            chars.Add(char.ToLowerInvariant(ch));
        }
        return new HashSet<string>(new string(chars.ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(t => t.Any(char.IsLetter)));
    }

    private static bool OverlapRefuted(VisualIssue issue, VisualContext context)
    {
        var candidates = ResolveCandidates(issue, context);
        if (candidates == null)
            return false;
        if (candidates.Any(set => set.Count == 0))
            return true; // a named participant cannot be any control on the form — hallucination
        for (var i = 0; i < candidates.Count; i++)
            for (var j = i + 1; j < candidates.Count; j++)
                foreach (var a in candidates[i])
                    foreach (var b in candidates[j])
                    {
                        var ix = Rectangle.Intersect(a.AbsoluteBounds, b.AbsoluteBounds);
                        if (!ix.IsEmpty && ix.Width > 0 && ix.Height > 0)
                            return false; // some candidate pair does overlap — the claim stands
                    }
        return candidates.Count >= 2; // claimed overlap, measured rectangles pairwise disjoint
    }

    private static bool ClippingRefuted(VisualIssue issue, VisualContext context)
    {
        var candidates = ResolveCandidates(issue, context);
        if (candidates == null)
            return false;
        if (candidates.Any(set => set.Count == 0))
            return true; // a named participant cannot be any control on the form — hallucination
        foreach (var set in candidates)
            foreach (var ctrl in set)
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
