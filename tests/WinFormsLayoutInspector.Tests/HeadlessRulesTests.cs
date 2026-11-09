using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector.Tests.TestFixture;

namespace WinFormsLayoutInspector.Tests;

[TestClass]
public class HeadlessRulesTests
{
    [TestMethod]
    public void GoodForm_ShouldHaveNoIssues()
    {
        var report = LayoutChecker.Check<GoodForm>();
        Assert.IsTrue(report.ErrorCount == 0, $"GoodForm should have no errors, but found {report.ErrorCount}");
    }

    [TestMethod]
    public void BrokenForm_ShouldHaveOverlaps()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        var overlaps = report.Issues.Where(i => i.RuleId == "L001").ToList();
        Assert.IsTrue(overlaps.Count > 0, $"BrokenForm should trigger L001. Controls: {report.Controls.Count}, Issues: {report.TotalCount}");
    }

    [TestMethod]
    public void BrokenForm_ShouldHaveClipping()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        var clipping = report.Issues.Where(i => i.RuleId == "L002").ToList();
        Assert.IsTrue(clipping.Count > 0, $"BrokenForm should trigger L002. Controls: {report.Controls.Count}");
    }

    [TestMethod]
    public void BrokenForm_ShouldHaveGaps()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        var gaps = report.Issues.Where(i => i.RuleId == "L003").ToList();
        Assert.IsTrue(gaps.Count > 0, $"BrokenForm should trigger L003. Controls: {report.Controls.Count}");
    }

    [TestMethod]
    public void BrokenForm_ShouldHaveScrollAccessible()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        var scroll = report.Issues.Where(i => i.RuleId == "L004").ToList();
        Assert.IsTrue(scroll.Count > 0, $"BrokenForm should trigger L004. Controls: {report.Controls.Count}");
    }

    [TestMethod]
    public void BrokenForm_ShouldHaveAutoSizeCorrect()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        var autoSize = report.Issues.Where(i => i.RuleId == "L006").ToList();
        Assert.IsTrue(autoSize.Count > 0, $"BrokenForm should trigger L006. Controls: {report.Controls.Count}");
    }

    [TestMethod]
    public void BrokenForm_ShouldHaveMinimumSize()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        var minimumSize = report.Issues.Where(i => i.RuleId == "L007").ToList();
        Assert.IsTrue(minimumSize.Count > 0, $"BrokenForm should trigger L007. Controls: {report.Controls.Count}");
    }

    [TestMethod]
    public void TlpForm_ShouldHaveAutoSizeConflict()
    {
        var report = LayoutChecker.Check<TlpForm>();
        var conflicts = report.Issues.Where(i => i.RuleId == "L009").ToList();
        Assert.IsTrue(conflicts.Count > 0, $"TlpForm should trigger L009. Issues: {report.TotalCount}");
    }

    [TestMethod]
    public void TlpForm_ShouldHaveNoErrors()
    {
        var report = LayoutChecker.Check<TlpForm>();
        Assert.AreEqual(0, report.ErrorCount, $"TlpForm should have no errors, but found {report.ErrorCount}");
    }

    [TestMethod]
    public void BrokenForm_ShouldHaveDockHierarchy()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        var dockHierarchy = report.Issues.Where(i => i.RuleId == "L005").ToList();
        Assert.IsTrue(dockHierarchy.Count > 0, $"BrokenForm should trigger L005. Controls: {report.Controls.Count}");
    }

    [TestMethod]
    public void BrokenForm_ShouldHaveErrorsAndWarnings()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        Assert.IsTrue(report.HasErrors, $"BrokenForm should have errors. Controls: {report.Controls.Count}, Issues: {report.TotalCount}");
        Assert.IsTrue(report.HasWarnings, "BrokenForm should have at least one warning");
    }

    [TestMethod]
    public void BrokenForm_AssertPass_ShouldThrow()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        Assert.ThrowsException<LayoutAssertException>(() => report.AssertPass());
    }

    [TestMethod]
    public void BrokenForm_ShouldReportControlCount()
    {
        var report = LayoutChecker.Check<BrokenFormForTests>();
        Assert.IsTrue(report.Controls.Count > 0, $"BrokenForm should have controls. Got {report.Controls.Count}");
    }
}
