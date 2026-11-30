using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit;
using Wtf.DesktopUiAudit.Cli;
using Wtf.DesktopUiAudit.Reporters;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Unit tests for ReportDiff — the issue-level diff behind `wtf-desktop-ui-audit diff`.
/// </summary>
[TestClass]
public class ReportDiffTests
{
    private static LayoutIssue Overlap(string control) =>
        LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, control, "Button", "Overlap", null);

    private static LayoutReport Report(params LayoutIssue[] issues) =>
        new(issues, Array.Empty<ControlRect>());

    [TestMethod]
    public void DiffJson_OutputIsMachineReadable_AndExitCode1OnAdded()
    {
        var dir = Path.Combine(Path.GetTempPath(), "WtfDesktopUiAuditDiffJson_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var beforePath = Path.Combine(dir, "before.json");
            var afterPath = Path.Combine(dir, "after.json");
            JsonReporter.Save(Report(Overlap("btn1")), beforePath);
            JsonReporter.Save(Report(Overlap("btn1"), Overlap("btn2")), afterPath);

            var origOut = Console.Out;
            var captured = new StringWriter();
            Console.SetOut(captured);
            int exit;
            try { exit = Program.Main(new[] { "diff", beforePath, afterPath, "--json" }); }
            finally { Console.SetOut(origOut); }

            Assert.AreEqual(1, exit);
            using var doc = System.Text.Json.JsonDocument.Parse(captured.ToString());
            Assert.AreEqual(1, doc.RootElement.GetProperty("added").GetInt32());
            Assert.AreEqual(1, doc.RootElement.GetProperty("unchanged").GetInt32());
            Assert.AreEqual("btn2",
                doc.RootElement.GetProperty("addedIssues")[0].GetProperty("control").GetString());
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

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
        // diff also accepts SARIF baselines (wtf-desktop-ui-audit diff --against baseline.sarif current.sarif).
        var before = SarifReporter.Parse(SarifReporter.Serialize(Report(Overlap("btn1"), Overlap("btn2"))));
        var after = SarifReporter.Parse(SarifReporter.Serialize(Report(Overlap("btn1"))));

        var (added, removed, unchanged) = ReportDiff.Compare(before, after);

        Assert.AreEqual(0, added.Count);
        Assert.AreEqual(1, removed.Count);
        Assert.AreEqual("btn2", removed[0].ControlName);
    }
}
