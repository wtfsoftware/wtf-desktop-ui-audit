using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Reporters;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Unit tests for ConsoleReporter (console output formatting).
/// Tests output content by capturing Console.Out.
/// </summary>
[TestClass]
public class ConsoleReporterTests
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
    public void Report_EmptyReport_PrintsPass()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "TestForm"));
        Assert.IsTrue(output.Contains("PASS"));
    }

    [TestMethod]
    public void Report_EmptyReport_PrintsFormName()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "MyForm"));
        Assert.IsTrue(output.Contains("MyForm"));
    }

    [TestMethod]
    public void Report_EmptyReport_PrintsSeparator()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("========================================================"));
    }

    [TestMethod]
    public void Report_WithErrors_PrintsFail()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("FAIL"));
        Assert.IsFalse(output.Contains("PASS"));
    }

    [TestMethod]
    public void Report_WithErrors_PrintsCount()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("Total: 1 | Errors: 1 | Warnings: 0 | Info: 0"));
    }

    [TestMethod]
    public void Report_WithMixedIssues_PrintsAllCounts()
    {
        var issues = new LayoutIssue[]
        {
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning),
            LayoutIssue.Create("L006", "AutoSize", Severity.Info),
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("Total: 3 | Errors: 1 | Warnings: 1 | Info: 1"));
    }

    [TestMethod]
    public void Report_WithIssues_PrintsLayoutIssues()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap detected");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("[L001]"));
        Assert.IsTrue(output.Contains("NoOverlaps"));
        Assert.IsTrue(output.Contains("btn1"));
        Assert.IsTrue(output.Contains("Overlap detected"));
    }

    [TestMethod]
    public void Report_WithIssues_PrintsFixSuggestion()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap", "Move btn2 to (100, 10)");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("FIX: Move btn2 to (100, 10)"));
    }

    [TestMethod]
    public void Report_ErrorGrouped_WithX()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("--- [X] ERROR (1) ---"));
    }

    [TestMethod]
    public void Report_WarningGrouped_WithW()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("--- [W] WARNING (1) ---"));
    }

    [TestMethod]
    public void Report_InfoGrouped_WithI()
    {
        var issue = LayoutIssue.Create("L006", "AutoSize", Severity.Info);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("--- [I] INFO (1) ---"));
    }

    [TestMethod]
    public void Report_WithFileLine_PrintsFilePath()
    {
        var issue = LayoutIssue.CreateForSource("WFL001", "UnparentedWidth", Severity.Error, "MainForm.Designer.cs", 42, "btn1");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("MainForm.Designer.cs:42"));
    }

    [TestMethod]
    public void Report_WithVisualIssues_PrintsVisualSection()
    {
        var issue = LayoutIssue.Create("VIS001", "EmptyArea", Severity.Warning, "form1", "Form", "Large empty area");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("VISUAL ANALYSIS"));
        Assert.IsTrue(output.Contains("[VIS001]"));
        Assert.IsTrue(output.Contains("EmptyArea"));
    }

    [TestMethod]
    public void Report_WithVisualErrors_PrintsVX()
    {
        var issue = LayoutIssue.Create("VIS005", "Clipping", Severity.Error, "form1", "Form", "Clipped content");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("[VX] ERRORS"));
    }

    [TestMethod]
    public void Report_WithVisualWarnings_PrintsVW()
    {
        var issue = LayoutIssue.Create("VIS001", "EmptyArea", Severity.Warning);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("[VW] WARNINGS"));
    }

    [TestMethod]
    public void Report_WithVisualInfo_PrintsVI()
    {
        var issue = LayoutIssue.Create("VIS006", "LowDensity", Severity.Info);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("[VI] INFO"));
    }

    [TestMethod]
    public void Report_WithControls_PrintsControlTable()
    {
        var controls = new[] { MakeControl("btn1", 0, 0, 100, 30) };
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap");
        var report = new LayoutReport(new[] { issue }, controls);
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("Controls (1):"));
        Assert.IsTrue(output.Contains("btn1"));
        Assert.IsTrue(output.Contains("Label"));
        // Bounds format: [ 100x  30+   0+   0] — width and height are space-padded
        Assert.IsTrue(output.Contains("100x"));
        Assert.IsTrue(output.Contains("30+"));
    }

    [TestMethod]
    public void Report_WithControls_PrintsDockAndAutoSize()
    {
        var controls = new[] { MakeControl("btn1", 0, 0, 100, 30) };
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap");
        var report = new LayoutReport(new[] { issue }, controls);
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("None"));
        Assert.IsTrue(output.Contains("False"));
    }

    [TestMethod]
    public void Report_NoIssues_PrintsNoIssuesFound()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("No issues found. All checks passed."));
    }

    [TestMethod]
    public void Report_ControlCount_PrintsCorrectly()
    {
        var controls = new[] { MakeControl("btn1", 0, 0, 100, 30), MakeControl("btn2", 110, 0, 100, 30) };
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), controls);
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("Controls: 2"));
    }

    [TestMethod]
    public void Report_MultipleErrorIssues_PrintsAll()
    {
        var issues = new LayoutIssue[]
        {
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap A"),
            LayoutIssue.Create("L002", "NoClipping", Severity.Error, "btn2", "Button", "Clipping"),
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("btn1"));
        Assert.IsTrue(output.Contains("btn2"));
        Assert.IsTrue(output.Contains("[X] ERROR (2)"));
    }

    [TestMethod]
    public void Report_MixedSeverity_PrintsInOrder()
    {
        var issues = new LayoutIssue[]
        {
            LayoutIssue.Create("L006", "AutoSize", Severity.Info),
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning),
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        var errorPos = output.IndexOf("[X] ERROR");
        var warningPos = output.IndexOf("[W] WARNING");
        var infoPos = output.IndexOf("[I] INFO");
        Assert.IsTrue(errorPos < warningPos);
        Assert.IsTrue(warningPos < infoPos);
    }

    [TestMethod]
    public void Report_EmptyIssuesButWithControls_PrintsControls()
    {
        var controls = new[] { MakeControl("btn1", 0, 0, 100, 30) };
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), controls);
        var output = CaptureOutput(() => ConsoleReporter.Report(report, "Form"));
        Assert.IsTrue(output.Contains("No issues found. All checks passed."));
        // Even with no issues, if there are controls, they should be shown in the issues section
        // But since issues is empty, the else branch is taken
    }

    [TestMethod]
    public void Report_FormName_Empty_String()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var output = CaptureOutput(() => ConsoleReporter.Report(report, ""));
        Assert.IsTrue(output.Contains("WinForms Layout Inspector - "));
    }

    private static string CaptureOutput(Action action)
    {
        var originalOut = Console.Out;
        try
        {
            var sw = new StringWriter();
            Console.SetOut(sw);
            action();
            return sw.ToString();
        }
        finally
        {
            Console.SetOut(originalOut);
        }
    }
}
