using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Wtf.DesktopUiAudit;
using Wtf.DesktopUiAudit.VisualAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Tests for VisionFindingVerifier: overlap/clipping claims are dropped only when the
/// measured rectangles provably refute them; everything else must survive.
/// </summary>
[TestClass]
public class VisionFindingVerifierTests
{
    private static ControlRect MakeControl(string name, string type, int x, int y, int w, int h,
        string? parentName = null, string? text = null)
    {
        return new ControlRect(name, type,
            new Rectangle(x, y, w, h), new Point(x, y), new Size(w, h),
            DockStyle.None, AnchorStyles.None, false, new Padding(0),
            0, 0, 0, 0, true, true, parentName, null, 0, text: text);
    }

    private static VisualContext MakeContext(params ControlRect[] controls)
        => new(null!, controls, new Size(600, 400), 96f, 96f, System.Array.Empty<byte>(), null!);

    private static VisualIssue MakeIssue(string visionType, string? controlName)
    {
        var issue = VisualIssue.Create("VIS007", "Vision" + visionType, Severity.Warning,
            $"vision reported {visionType} on {controlName}", controlName: controlName);
        if (visionType != null)
            issue.Metadata["visionType"] = visionType;
        return issue;
    }

    [TestMethod]
    public void Overlap_FarApartControls_IsRefuted()
    {
        var ctx = MakeContext(
            MakeControl("btnSave", "Button", 30, 100, 120, 30),
            MakeControl("btnCancel", "Button", 30, 200, 120, 30));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "btnSave, btnCancel") };

        var kept = VisionFindingVerifier.Verify(issues, ctx, out var refuted);

        Assert.AreEqual(0, kept.Count);
        Assert.AreEqual(1, refuted.Count);
    }

    [TestMethod]
    public void Overlap_ResolvedByVisibleText_IsRefuted()
    {
        var ctx = MakeContext(
            MakeControl("btnSave", "Button", 30, 100, 120, 30, text: "Save"),
            MakeControl("btnCancel", "Button", 30, 200, 120, 30, text: "Cancel"));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "Save, Cancel") };

        Assert.AreEqual(0, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void Overlap_RealIntersection_IsKept()
    {
        var ctx = MakeContext(
            MakeControl("a", "Panel", 10, 10, 100, 100),
            MakeControl("b", "Panel", 50, 50, 100, 100));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "a, b") };

        Assert.AreEqual(1, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void Overlap_TouchingEdges_IsRefuted()
    {
        // sharing an edge is not an overlap — exactly the model's "near-touching" FP
        var ctx = MakeContext(
            MakeControl("a", "Panel", 10, 10, 100, 100),
            MakeControl("b", "Panel", 110, 10, 100, 100));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "a, b") };

        Assert.AreEqual(0, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void Overlap_UnresolvableControlName_IsRefuted()
    {
        // strict policy: "Ghost" shares no token with any visible control, so the claimed
        // participant cannot exist — the finding is noise even though btnSave itself resolves
        var ctx = MakeContext(
            MakeControl("btnSave", "Button", 30, 100, 120, 30),
            MakeControl("btnCancel", "Button", 30, 200, 120, 30));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "btnSave, Ghost") };

        Assert.AreEqual(0, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void Overlap_SingleNamedControl_IsKept()
    {
        var ctx = MakeContext(MakeControl("btnSave", "Button", 30, 100, 120, 30));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "btnSave") };

        Assert.AreEqual(1, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void Overlap_QaParserMetadataArray_IsRefuted()
    {
        // VisionQaJsonParser path: names arrive as string[] in Metadata["controls"]
        var ctx = MakeContext(
            MakeControl("a", "Panel", 10, 10, 50, 50),
            MakeControl("b", "Panel", 200, 10, 50, 50));
        var issue = MakeIssue("overlap", null);
        issue.Metadata["controls"] = new[] { "a", "b" };

        Assert.AreEqual(0, VisionFindingVerifier.Verify(new List<VisualIssue> { issue }, ctx).Count);
    }

    [TestMethod]
    public void Clipping_ControlInsideParent_IsRefuted()
    {
        var ctx = MakeContext(
            MakeControl("panel1", "Panel", 0, 0, 200, 200),
            MakeControl("child", "Button", 10, 10, 100, 30, parentName: "panel1"));
        var issues = new List<VisualIssue> { MakeIssue("clipping", "child") };

        Assert.AreEqual(0, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void Clipping_ControlOutsideParent_IsKept()
    {
        var ctx = MakeContext(
            MakeControl("panel1", "Panel", 0, 0, 80, 80),
            MakeControl("child", "Button", 60, 60, 100, 30, parentName: "panel1"));
        var issues = new List<VisualIssue> { MakeIssue("clipping", "child") };

        Assert.AreEqual(1, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void Clipping_UnknownParent_IsKept()
    {
        var ctx = MakeContext(MakeControl("child", "Button", 60, 60, 100, 30, parentName: "gone"));
        var issues = new List<VisualIssue> { MakeIssue("clipping", "child") };

        Assert.AreEqual(1, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [DataTestMethod]
    [DataRow("misalignment")]
    [DataRow("color_contrast")]
    [DataRow("accessibility")]
    [DataRow("unknown-type")]
    public void NonGeometricTypes_AreNeverRefuted(string type)
    {
        var ctx = MakeContext(
            MakeControl("a", "Panel", 10, 10, 50, 50),
            MakeControl("b", "Panel", 200, 10, 50, 50));
        var issues = new List<VisualIssue> { MakeIssue(type, "a, b") };

        Assert.AreEqual(1, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void IssueWithoutTypeMetadata_IsKept()
    {
        var ctx = MakeContext(MakeControl("a", "Panel", 10, 10, 50, 50));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "a") };
        issues[0].Metadata.Clear(); // prose-path issues carry no visionType

        Assert.AreEqual(1, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void Overlap_AllNamesUnresolvable_IsRefuted()
    {
        // strict policy: every name invented (the live-demo case: "Button1, TextBox1"
        // on a form whose controls are Label + Button) — the claim has no referent at all
        var ctx = MakeContext(
            MakeControl("lblTitle", "Label", 30, 100, 120, 30, text: "Save"),
            MakeControl("btnOk", "Button", 30, 200, 120, 30));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "Button1, TextBox1") };

        var kept = VisionFindingVerifier.Verify(issues, ctx, out var refuted);

        Assert.AreEqual(0, kept.Count);
        Assert.AreEqual(1, refuted.Count);
    }

    [TestMethod]
    public void Clipping_AllNamesUnresolvable_IsRefuted()
    {
        var ctx = MakeContext(MakeControl("button1", "Button", 30, 200, 120, 30));
        var issues = new List<VisualIssue> { MakeIssue("clipping", "GhostBox") };

        Assert.AreEqual(0, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void Overlap_NoNamedControls_IsKept()
    {
        // nothing named at all (prose/general claim) — unjudgable, keep
        var ctx = MakeContext(MakeControl("a", "Panel", 10, 10, 50, 50));
        var issues = new List<VisualIssue> { MakeIssue("overlap", null) };

        Assert.AreEqual(1, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void LooseDescriptiveNames_ResolveAndAreGeometryJudged()
    {
        // "the Title label" / "the OK button" resolve via token match on Text/Type,
        // so descriptive model references get measured instead of waved through
        var ctx = MakeContext(
            MakeControl("lblTitle", "Label", 10, 10, 120, 30, text: "Title"),
            MakeControl("btnOk", "Button", 10, 200, 80, 30, text: "OK"));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "the Title label, the OK button") };

        Assert.AreEqual(0, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void TypeTokenMatch_ResolvesGuessedAutoName()
    {
        // model guesses "TextBox1"; real control is txtInput but of type TextBox —
        // shared type token resolves it, then disjoint rects refute the overlap
        var ctx = MakeContext(
            MakeControl("txtInput", "TextBox", 10, 10, 120, 30),
            MakeControl("btnOk", "Button", 10, 200, 80, 30));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "TextBox1, btnOk") };

        Assert.AreEqual(0, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void AmbiguousLooseNames_RealOverlap_IsKept()
    {
        // "the left panel"/"the right panel" both token-match both panels —
        // ambiguity must never refute: any candidate pair intersecting keeps the claim
        var ctx = MakeContext(
            MakeControl("panelLeft", "Panel", 10, 10, 100, 100),
            MakeControl("panelRight", "Panel", 50, 50, 100, 100));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "the left panel, the right panel") };

        Assert.AreEqual(1, VisionFindingVerifier.Verify(issues, ctx).Count);
    }

    [TestMethod]
    public void HiddenControls_AreNotResolvable()
    {
        var hidden = new ControlRect("a", "Panel",
            new Rectangle(10, 10, 50, 50), new Point(10, 10), new Size(50, 50),
            DockStyle.None, AnchorStyles.None, false, new Padding(0),
            0, 0, 0, 0, false, true, null, null, 0);
        var ctx = MakeContext(
            hidden,
            MakeControl("b", "Panel", 200, 10, 50, 50));
        var issues = new List<VisualIssue> { MakeIssue("overlap", "a, b") };

        // a hidden control has no pixels in the screenshot — a claim naming it is refuted
        Assert.AreEqual(0, VisionFindingVerifier.Verify(issues, ctx).Count);
    }
}
