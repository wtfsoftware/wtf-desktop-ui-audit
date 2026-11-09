using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Reporters;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// GitHubActionsReporter: Tests for GitHub Actions annotation output.
/// </summary>
[TestClass]
public class GitHubActionsReporterTests
{
    private StringWriter? _stringWriter;
    private ConsoleSet? _consoleSet;

    [TestInitialize]
    public void Setup()
    {
        _stringWriter = new StringWriter();
        _consoleSet = new ConsoleSet(_stringWriter);
    }

    [TestCleanup]
    public void Cleanup()
    {
        _consoleSet?.Restore();
        _stringWriter?.Dispose();
    }

    [TestMethod]
    public void Report_EmptyReport_PrintsNothing()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        GitHubActionsReporter.Report(report, "EmptyForm");

        Assert.AreEqual(string.Empty, _stringWriter.ToString().Trim());
    }

    [TestMethod]
    public void Report_SingleError_PrintsErrorAnnotation()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(
                ruleId: "L001",
                ruleName: "NoOverlaps",
                severity: Severity.Error,
                detail: "Two buttons overlap")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        GitHubActionsReporter.Report(report, "MyForm");

        var output = _stringWriter.ToString();
        Assert.IsTrue(output.Contains("::error"));
        Assert.IsTrue(output.Contains("L001 NoOverlaps"));
        Assert.IsTrue(output.Contains("Two buttons overlap"));
    }

    [TestMethod]
    public void Report_SingleWarning_PrintsWarningAnnotation()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(
                ruleId: "L002",
                ruleName: "NoClipping",
                severity: Severity.Warning,
                detail: "Control may be clipped")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        GitHubActionsReporter.Report(report, "MyForm");

        var output = _stringWriter.ToString();
        Assert.IsTrue(output.Contains("::warning"));
        Assert.IsFalse(output.Contains("::error"));
    }

    [TestMethod]
    public void Report_SingleInfo_PrintsWarningAnnotation()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(
                ruleId: "L003",
                ruleName: "NoGaps",
                severity: Severity.Info,
                detail: "Minor gap detected")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        GitHubActionsReporter.Report(report, "MyForm");

        var output = _stringWriter.ToString();
        Assert.IsTrue(output.Contains("::warning"));
    }

    [TestMethod]
    public void Report_MultipleIssues_PrintsMultipleAnnotations()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap detected"),
            LayoutIssue.Create(ruleId: "L002", ruleName: "NoClipping", severity: Severity.Warning, detail: "Clipping detected"),
            LayoutIssue.Create(ruleId: "L003", ruleName: "NoGaps", severity: Severity.Error, detail: "Gap detected")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        GitHubActionsReporter.Report(report, "MyForm");

        var output = _stringWriter.ToString();
        var lines = output.Trim().Split('\n');
        Assert.AreEqual(3, lines.Length);
    }

    [TestMethod]
    public void Report_WithFilePath_IncludesFileAnnotation()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.CreateForSource(
                ruleId: "L001",
                ruleName: "NoOverlaps",
                severity: Severity.Error,
                filePath: "C:\\project\\Form1.cs",
                line: 42,
                detail: "Overlap")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        GitHubActionsReporter.Report(report, "MyForm");

        var output = _stringWriter.ToString();
        Assert.IsTrue(output.Contains("file=C:\\project\\Form1.cs"));
        Assert.IsTrue(output.Contains("line=42"));
    }

    [TestMethod]
    public void Report_WithRegion_IncludesRegionInMessage()
    {
        var issue = LayoutIssue.CreateWithRegion(
            ruleId: "L001",
            ruleName: "NoOverlaps",
            severity: Severity.Error,
            region: new Rect(10, 20, 100, 50),
            detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        GitHubActionsReporter.Report(report, "MyForm");

        var output = _stringWriter.ToString();
        Assert.IsTrue(output.Contains("Region: [10,20,100x50]"));
    }

    [TestMethod]
    public void Report_SpecialCharsInDetail_Escaped()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Detail with 'quotes'")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        GitHubActionsReporter.Report(report, "MyForm");

        var output = _stringWriter.ToString();
        Assert.IsTrue(output.Contains("Detail with \"quotes\""));
    }

    [TestMethod]
    public void Report_NewlinesInDetail_Normalized()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Line1\r\nLine2\rLine3")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        GitHubActionsReporter.Report(report, "MyForm");

        var output = _stringWriter.ToString();
        Assert.IsFalse(output.Contains("Line1\r\n"));
        Assert.IsFalse(output.Contains("Line2\rLine3"));
    }

    [TestMethod]
    public void ReportFile_EmptyReport_CreatesEmptyFile()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var filePath = Path.Combine(Path.GetTempPath(), $"gha_{Guid.NewGuid():N}.txt");

        try
        {
            GitHubActionsReporter.ReportFile(report, filePath, "EmptyForm");

            Assert.IsTrue(File.Exists(filePath));
            var content = File.ReadAllText(filePath);
            Assert.AreEqual(string.Empty, content);
        }
        finally
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    [TestMethod]
    public void ReportFile_SingleIssue_CreatesFileWithContent()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var filePath = Path.Combine(Path.GetTempPath(), $"gha_{Guid.NewGuid():N}.txt");

        try
        {
            GitHubActionsReporter.ReportFile(report, filePath, "MyForm");

            Assert.IsTrue(File.Exists(filePath));
            var content = File.ReadAllText(filePath);
            Assert.IsTrue(content.Contains("::error"));
            Assert.IsTrue(content.Contains("L001 NoOverlaps"));
            Assert.IsTrue(content.Contains("Overlap"));
        }
        finally
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    [TestMethod]
    public void ReportFile_MultipleIssues_CreatesFileWithAllLines()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Error"),
            LayoutIssue.Create(ruleId: "L002", ruleName: "NoClipping", severity: Severity.Warning, detail: "Warning")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var filePath = Path.Combine(Path.GetTempPath(), $"gha_{Guid.NewGuid():N}.txt");

        try
        {
            GitHubActionsReporter.ReportFile(report, filePath, "MyForm");

            Assert.IsTrue(File.Exists(filePath));
            var lines = File.ReadAllLines(filePath);
            Assert.AreEqual(2, lines.Length);
            Assert.IsTrue(lines[0].Contains("::error"));
            Assert.IsTrue(lines[1].Contains("::warning"));
        }
        finally
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    [TestMethod]
    public void ReportFile_WithRegion_IncludesRegion()
    {
        var issue = LayoutIssue.CreateWithRegion(
            ruleId: "L001",
            ruleName: "NoOverlaps",
            severity: Severity.Error,
            region: new Rect(5, 10, 20, 30),
            detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());
        var filePath = Path.Combine(Path.GetTempPath(), $"gha_{Guid.NewGuid():N}.txt");

        try
        {
            GitHubActionsReporter.ReportFile(report, filePath, "MyForm");

            var content = File.ReadAllText(filePath);
            Assert.IsTrue(content.Contains("Region: [5,10,20x30]"));
        }
        finally
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    private sealed class ConsoleSet : IDisposable
    {
        private readonly TextWriter _originalOut;
        private readonly TextWriter _replacement;

        public ConsoleSet(TextWriter replacement)
        {
            _originalOut = Console.Out;
            _replacement = replacement;
            Console.SetOut(_replacement);
        }

        public void Restore()
        {
            Console.SetOut(_originalOut);
        }

        public void Dispose()
        {
            Restore();
        }
    }
}
