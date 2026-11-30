using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit.Analyzers;
using Wtf.DesktopUiAudit.Analyzers.Static.Rules;

namespace Wtf.DesktopUiAudit.Tests;

[TestClass]
public class AnalyzerTests
{
    [TestMethod]
    public void LayoutAnalyzerGroup_ExposesAllSixRules()
    {
        var group = new LayoutAnalyzerGroup();
        var descriptors = group.SupportedDiagnostics;
        Assert.AreEqual(6, descriptors.Length, "Should expose exactly 6 analyzer rules");
        Assert.AreEqual("WFL001", descriptors[0].Id);
        Assert.AreEqual("WFL002", descriptors[1].Id);
        Assert.AreEqual("WFL003", descriptors[2].Id);
        Assert.AreEqual("WFL004", descriptors[3].Id);
        Assert.AreEqual("WFL005", descriptors[4].Id);
        Assert.AreEqual("WFL006", descriptors[5].Id);
    }

    [TestMethod]
    public void UnparentedWidthAnalyzer_HasCorrectDiagnosticInfo()
    {
        var analyzer = new UnparentedWidthAnalyzer();
        var descriptors = analyzer.SupportedDiagnostics;
        Assert.AreEqual(1, descriptors.Length);
        Assert.AreEqual("WFL001", descriptors[0].Id);
        Assert.AreEqual("Width of unparented control", descriptors[0].Title.ToString());
        Assert.AreEqual(DiagnosticSeverity.Error, descriptors[0].DefaultSeverity);
    }

    [TestMethod]
    public void AutoSizeConflictAnalyzer_HasCorrectDiagnosticInfo()
    {
        var analyzer = new AutoSizeConflictAnalyzer();
        var descriptors = analyzer.SupportedDiagnostics;
        Assert.AreEqual(1, descriptors.Length);
        Assert.AreEqual("WFL002", descriptors[0].Id);
        Assert.AreEqual("AutoSize + Width conflict", descriptors[0].Title.ToString());
        Assert.AreEqual(DiagnosticSeverity.Error, descriptors[0].DefaultSeverity);
    }

    [TestMethod]
    public void DockConflictAnalyzer_HasCorrectDiagnosticInfo()
    {
        var analyzer = new DockConflictAnalyzer();
        var descriptors = analyzer.SupportedDiagnostics;
        Assert.AreEqual(1, descriptors.Length);
        Assert.AreEqual("WFL003", descriptors[0].Id);
        Assert.AreEqual("Dock=Fill inside Dock=Fill", descriptors[0].Title.ToString());
        Assert.AreEqual(DiagnosticSeverity.Warning, descriptors[0].DefaultSeverity);
    }

    [TestMethod]
    public void FixedSizeInFlowAnalyzer_HasCorrectDiagnosticInfo()
    {
        var analyzer = new FixedSizeInFlowAnalyzer();
        var descriptors = analyzer.SupportedDiagnostics;
        Assert.AreEqual(1, descriptors.Length);
        Assert.AreEqual("WFL004", descriptors[0].Id);
        Assert.AreEqual("Fixed width in TopDown FlowLayoutPanel", descriptors[0].Title.ToString());
        Assert.AreEqual(DiagnosticSeverity.Warning, descriptors[0].DefaultSeverity);
    }

    [TestMethod]
    public void ManualLocationInFlowAnalyzer_HasCorrectDiagnosticInfo()
    {
        var analyzer = new ManualLocationInFlowAnalyzer();
        var descriptors = analyzer.SupportedDiagnostics;
        Assert.AreEqual(1, descriptors.Length);
        Assert.AreEqual("WFL005", descriptors[0].Id);
        Assert.AreEqual("Manual Location in FlowLayoutPanel", descriptors[0].Title.ToString());
        Assert.AreEqual(DiagnosticSeverity.Warning, descriptors[0].DefaultSeverity);
    }

    [TestMethod]
    public void FontReassignLeakAnalyzer_HasCorrectDiagnosticInfo()
    {
        var analyzer = new FontReassignLeakAnalyzer();
        var descriptors = analyzer.SupportedDiagnostics;
        Assert.AreEqual(1, descriptors.Length);
        Assert.AreEqual("WFL006", descriptors[0].Id);
        Assert.AreEqual("Font re-assignment leaks the previous font", descriptors[0].Title.ToString());
        Assert.AreEqual(DiagnosticSeverity.Warning, descriptors[0].DefaultSeverity);
    }

    [TestMethod]
    public void AllAnalyzers_DiagnosticIdsAreSequential()
    {
        var expectedIds = new[] { "WFL001", "WFL002", "WFL003", "WFL004", "WFL005", "WFL006" };
        var ids = new List<string>();
        ids.Add(new UnparentedWidthAnalyzer().SupportedDiagnostics[0].Id);
        ids.Add(new AutoSizeConflictAnalyzer().SupportedDiagnostics[0].Id);
        ids.Add(new DockConflictAnalyzer().SupportedDiagnostics[0].Id);
        ids.Add(new FixedSizeInFlowAnalyzer().SupportedDiagnostics[0].Id);
        ids.Add(new ManualLocationInFlowAnalyzer().SupportedDiagnostics[0].Id);
        ids.Add(new FontReassignLeakAnalyzer().SupportedDiagnostics[0].Id);
        CollectionAssert.AreEqual(expectedIds, ids);
    }

    [TestMethod]
    public void AllAnalyzers_AllEnabledByDefault()
    {
        var analyzers = new List<object>
        {
            new UnparentedWidthAnalyzer(),
            new AutoSizeConflictAnalyzer(),
            new DockConflictAnalyzer(),
            new FixedSizeInFlowAnalyzer(),
            new ManualLocationInFlowAnalyzer(),
            new FontReassignLeakAnalyzer(),
        };

        foreach (var a in analyzers)
        {
            var desc = ((dynamic)a).SupportedDiagnostics[0];
            Assert.IsTrue(desc.IsEnabledByDefault, $"{desc.Id} should be enabled by default");
        }
    }
}
