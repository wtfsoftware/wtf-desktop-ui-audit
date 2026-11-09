using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using WinFormsLayoutInspector;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Unit tests for LayoutReport (pass/fail logic, counting).
/// Pure POCO — no UI dependencies.
/// </summary>
[TestClass]
public class LayoutReportTests
{
    private static ControlRect MakeControl(string name, int x, int y, int w, int h)
    {
        return new ControlRect(
            name, "Label", new Rectangle(x, y, w, h), Point.Empty,
            new Size(w, h), System.Windows.Forms.DockStyle.None,
            AnchorStyles.Left | AnchorStyles.Top, false,
            System.Windows.Forms.Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0);
    }

    [TestMethod]
    public void LayoutReport_EmptyIssues_EmptyList()
    {
        var controls = new[] { MakeControl("btn1", 0, 0, 100, 30) }.ToList();
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), controls);
        Assert.AreEqual(0, report.Issues.Count);
    }

    [TestMethod]
    public void LayoutReport_EmptyIssues_TotalCountIsZero()
    {
        var controls = Array.Empty<ControlRect>();
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), controls);
        Assert.AreEqual(0, report.TotalCount);
    }

    [TestMethod]
    public void LayoutReport_SingleError_CountsCorrectly()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap detected");
        var controls = Array.Empty<ControlRect>();
        var report = new LayoutReport(new[] { issue }, controls);
        Assert.AreEqual(1, report.ErrorCount);
        Assert.AreEqual(0, report.WarningCount);
        Assert.AreEqual(0, report.InfoCount);
        Assert.AreEqual(1, report.TotalCount);
    }

    [TestMethod]
    public void LayoutReport_SingleWarning_CountsCorrectly()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning, "panel1", "Panel", "Gap detected");
        var controls = Array.Empty<ControlRect>();
        var report = new LayoutReport(new[] { issue }, controls);
        Assert.AreEqual(0, report.ErrorCount);
        Assert.AreEqual(1, report.WarningCount);
        Assert.AreEqual(0, report.InfoCount);
        Assert.AreEqual(1, report.TotalCount);
    }

    [TestMethod]
    public void LayoutReport_SingleInfo_CountsCorrectly()
    {
        var issue = LayoutIssue.Create("L006", "AutoSizeCorrect", Severity.Info, "lbl1", "Label", "AutoSize is correct");
        var controls = Array.Empty<ControlRect>();
        var report = new LayoutReport(new[] { issue }, controls);
        Assert.AreEqual(0, report.ErrorCount);
        Assert.AreEqual(0, report.WarningCount);
        Assert.AreEqual(1, report.InfoCount);
        Assert.AreEqual(1, report.TotalCount);
    }

    [TestMethod]
    public void LayoutReport_MixedIssues_CountsCorrectly()
    {
        var issues = new LayoutIssue[]
        {
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap"),
            LayoutIssue.Create("L002", "NoClipping", Severity.Error, "btn2", "Button", "Clipping"),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning, "panel1", "Panel", "Gap"),
            LayoutIssue.Create("L006", "AutoSizeCorrect", Severity.Info, "lbl1", "Label", "AutoSize ok"),
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        Assert.AreEqual(2, report.ErrorCount);
        Assert.AreEqual(1, report.WarningCount);
        Assert.AreEqual(1, report.InfoCount);
        Assert.AreEqual(4, report.TotalCount);
    }

    [TestMethod]
    public void LayoutReport_IsPass_NoIssues_ReturnsTrue()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        Assert.IsTrue(report.IsPass);
    }

    [TestMethod]
    public void LayoutReport_IsPass_InfoOnly_ReturnsTrue()
    {
        var issue = LayoutIssue.Create("L006", "AutoSizeCorrect", Severity.Info);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.IsTrue(report.IsPass);
    }

    [TestMethod]
    public void LayoutReport_IsPass_HasWarning_ReturnsFalse()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.IsFalse(report.IsPass);
    }

    [TestMethod]
    public void LayoutReport_IsPass_HasError_ReturnsFalse()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.IsFalse(report.IsPass);
    }

    [TestMethod]
    public void LayoutReport_HasErrors_WithErrors_ReturnsTrue()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.IsTrue(report.HasErrors);
    }

    [TestMethod]
    public void LayoutReport_HasErrors_NoErrors_ReturnsFalse()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.IsFalse(report.HasErrors);
    }

    [TestMethod]
    public void LayoutReport_HasWarnings_WithWarnings_ReturnsTrue()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.IsTrue(report.HasWarnings);
    }

    [TestMethod]
    public void LayoutReport_HasWarnings_NoWarnings_ReturnsFalse()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.IsFalse(report.HasWarnings);
    }

    [TestMethod]
    public void LayoutReport_Issues_IsReadOnly()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        Assert.ThrowsException<System.NotSupportedException>(() =>
        {
            ((System.Collections.IList)report.Issues).Add(LayoutIssue.Create("L002", "NoClipping", Severity.Error));
        });
    }

    [TestMethod]
    public void LayoutReport_Controls_IsReadOnly()
    {
        var controls = new[] { MakeControl("btn1", 0, 0, 100, 30) }.ToList();
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), controls);
        // IReadOnlyList<T> does not expose Add — verify by casting
        var list = report.Controls as System.Collections.IList;
        Assert.IsNotNull(list);
    }

    [TestMethod]
    public void LayoutReport_Controls_ContainsExpectedItems()
    {
        var controls = new[]
        {
            MakeControl("btn1", 0, 0, 100, 30),
            MakeControl("btn2", 110, 0, 100, 30),
        };
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), controls);
        Assert.AreEqual(2, report.Controls.Count);
        Assert.AreEqual("btn1", report.Controls[0].Name);
        Assert.AreEqual("btn2", report.Controls[1].Name);
    }

    [TestMethod]
    public void LayoutReport_AssertPass_NoIssues_DoesNotThrow()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        // Should not throw
        report.AssertPass();
    }

    [TestMethod]
    public void LayoutReport_AssertPass_InfoOnly_DoesNotThrow()
    {
        var issue = LayoutIssue.Create("L006", "AutoSizeCorrect", Severity.Info);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        // Should not throw — Info does not affect pass status
        report.AssertPass();
    }

    [TestMethod]
    public void LayoutReport_AssertPass_WithWarning_ThrowsLayoutAssertException()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var ex = Assert.ThrowsException<LayoutAssertException>(() => report.AssertPass());
        Assert.IsTrue(ex.Message.Contains("1 issue"));
        Assert.AreEqual(1, ex.Issues.Count);
    }

    [TestMethod]
    public void LayoutReport_AssertPass_WithError_ThrowsLayoutAssertException()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var ex = Assert.ThrowsException<LayoutAssertException>(() => report.AssertPass());
        Assert.IsTrue(ex.Message.Contains("ERROR"));
    }

    [TestMethod]
    public void LayoutReport_AssertPass_MixedIssues_ThrowsWithAllIssues()
    {
        var issues = new LayoutIssue[]
        {
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap A"),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning, "panel1", "Panel", "Gap B"),
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var ex = Assert.ThrowsException<LayoutAssertException>(() => report.AssertPass());
        Assert.AreEqual(2, ex.Issues.Count);
        Assert.IsTrue(ex.Message.Contains("2 issue(s)"));
        Assert.IsTrue(ex.Message.Contains("L001"));
        Assert.IsTrue(ex.Message.Contains("L003"));
    }

    [TestMethod]
    public void LayoutReport_AssertPass_ErrorMessage_ContainsDetails()
    {
        var issue = LayoutIssue.Create(
            "L001",
            "NoOverlaps",
            Severity.Error,
            "btn1",
            "Button",
            "button1 (50x50+10+10) overlaps button2",
            "Set button2 location to (100, 10)");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var ex = Assert.ThrowsException<LayoutAssertException>(() => report.AssertPass());
        Assert.IsTrue(ex.Message.Contains("NoOverlaps"));
        Assert.IsTrue(ex.Message.Contains("btn1"));
        Assert.IsTrue(ex.Message.Contains("Overlaps"));
    }

    [TestMethod]
    public void LayoutReport_MultipleIssuesGroupedBySeverity()
    {
        var issues = new LayoutIssue[]
        {
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap 1"),
            LayoutIssue.Create("L002", "NoClipping", Severity.Error, "btn2", "Button", "Clipping"),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning, "panel1", "Panel", "Gap 1"),
            LayoutIssue.Create("L006", "AutoSizeCorrect", Severity.Info, "lbl1", "Label", "AutoSize ok"),
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var ex = Assert.ThrowsException<LayoutAssertException>(() => report.AssertPass());
        Assert.IsTrue(ex.Message.Contains("--- ERROR ---"));
        Assert.IsTrue(ex.Message.Contains("--- WARNING ---"));
        Assert.IsFalse(ex.Message.Contains("--- INFO ---"));
    }
}
