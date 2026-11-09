using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Cli;
using WinFormsLayoutInspector.Reporters;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Unit tests for ReportDiff — the issue-level diff behind `winformslint diff`.
/// </summary>
[TestClass]
public class ReportDiffTests
{
    private static LayoutIssue Overlap(string control) =>
        LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, control, "Button", "Overlap", null);

    private static LayoutReport Report(params LayoutIssue[] issues) =>
        new(issues, Array.Empty<ControlRect>());

    [TestMethod]
    public void Compare_IdenticalReports_NoAddedOrRemoved()
    {
        var report = Report(Overlap("btn1"), Overlap("btn2"));

        var (added, removed, unchanged) = ReportDiff.Compare(report, report);

        Assert.AreEqual(0, added.Count);
        Assert.AreEqual(0, removed.Count);
        Assert.AreEqual(2, unchanged);
    }

    [TestMethod]
    public void Compare_NewIssue_DetectedAsAdded()
    {
        var before = Report(Overlap("btn1"));
        var after = Report(Overlap("btn1"), Overlap("btn2"));

        var (added, removed, unchanged) = ReportDiff.Compare(before, after);

        Assert.AreEqual(1, added.Count);
        Assert.AreEqual("btn2", added[0].ControlName);
        Assert.AreEqual(0, removed.Count);
    }

    [TestMethod]
    public void Compare_FixedIssue_DetectedAsRemoved()
    {
        var before = Report(Overlap("btn1"), Overlap("btn2"));
        var after = Report(Overlap("btn1"));

        var (added, removed, unchanged) = ReportDiff.Compare(before, after);

        Assert.AreEqual(0, added.Count);
        Assert.AreEqual(1, removed.Count);
        Assert.AreEqual("btn2", removed[0].ControlName);
    }

    [TestMethod]
    public void Compare_DuplicateKeys_UsesMultisetSemantics()
    {
        var before = Report(Overlap("a"), Overlap("a"), Overlap("b"));
        var after = Report(Overlap("a"));

        var (added, removed, unchanged) = ReportDiff.Compare(before, after);

        Assert.AreEqual(0, added.Count);
        Assert.AreEqual(2, removed.Count);
        Assert.AreEqual(1, unchanged);
    }

    [TestMethod]
    public void Compare_DifferentRuleSameControl_CountsAsAddedAndRemoved()
    {
        var before = Report(Overlap("btn1"));
        var after = Report(LayoutIssue.Create("L002", "NoClipping", Severity.Error, "btn1", "Button", "Clipped", null));

        var (added, removed, unchanged) = ReportDiff.Compare(before, after);

        Assert.AreEqual(1, added.Count);
        Assert.AreEqual(1, removed.Count);
        Assert.AreEqual(0, unchanged);
    }

    [TestMethod]
    public void Compare_AgainstParsedJsonReport_Works()
    {
        // diff consumes JSON files written by `check --format json` — verify the round trip feeds diff.
        var json = JsonReporter.Serialize(Report(Overlap("btn1")));
        var parsed = JsonReporter.Parse(json);

        var (added, removed, unchanged) = ReportDiff.Compare(Report(), parsed);

        Assert.AreEqual(1, added.Count);
        Assert.AreEqual(0, removed.Count);
        Assert.AreEqual(0, unchanged);
    }

    [TestMethod]
    public void Compare_AgainstParsedSarifReports_Works()
    {
        // diff also accepts SARIF baselines (winformslint diff --against baseline.sarif current.sarif).
        var before = SarifReporter.Parse(SarifReporter.Serialize(Report(Overlap("btn1"), Overlap("btn2"))));
        var after = SarifReporter.Parse(SarifReporter.Serialize(Report(Overlap("btn1"))));

        var (added, removed, unchanged) = ReportDiff.Compare(before, after);

        Assert.AreEqual(0, added.Count);
        Assert.AreEqual(1, removed.Count);
        Assert.AreEqual("btn2", removed[0].ControlName);
    }
}
