using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Reporters;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// HtmlReporter: Tests for HTML report generation and file saving.
/// </summary>
[TestClass]
public class HtmlReporterTests
{
    [TestMethod]
    public void Generate_EmptyReport_ReturnsValidHtml()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("<!DOCTYPE html>"));
        Assert.IsTrue(html.Contains("<html"));
        Assert.IsTrue(html.Contains("<title>Layout Report — MyForm</title>"));
    }

    [TestMethod]
    public void Generate_PassReport_IncludesPassStatus()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("class=\"status pass\""));
        Assert.IsTrue(html.Contains(">PASS<"));
    }

    [TestMethod]
    public void Generate_FailReport_IncludesFailStatus()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("class=\"status fail\""));
        Assert.IsTrue(html.Contains(">FAIL<"));
    }

    [TestMethod]
    public void Generate_WithIssues_IncludesSummaryCards()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap"),
            LayoutIssue.Create(ruleId: "L002", ruleName: "NoClipping", severity: Severity.Warning, detail: "Clip"),
            LayoutIssue.Create(ruleId: "L003", ruleName: "NoGaps", severity: Severity.Info, detail: "Gap")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains(">3<"));
        Assert.IsTrue(html.Contains(">Errors<"));
        Assert.IsTrue(html.Contains(">Warnings<"));
        Assert.IsTrue(html.Contains(">Info<"));
    }

    [TestMethod]
    public void Generate_WithErrors_IncludesErrorCard()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Two buttons overlap")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("<h1>Layout Report: MyForm</h1>"));
        Assert.IsTrue(html.Contains("<div class=\"card-header\">Layout Issues</div>"));
        Assert.IsTrue(html.Contains("[L001]"));
        Assert.IsTrue(html.Contains("NoOverlaps"));
        Assert.IsTrue(html.Contains("Two buttons overlap"));
        Assert.IsTrue(html.Contains("class=\"issue error\""));
    }

    [TestMethod]
    public void Generate_WithVisualIssues_IncludesVisualCard()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "VIS001", ruleName: "TextOverflow", severity: Severity.Warning, detail: "Text clipped")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("Visual Analysis (1 issues)"));
        Assert.IsTrue(html.Contains("[VIS001]"));
    }

    [TestMethod]
    public void Generate_MixedIssues_SeparatesLayoutAndVisual()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap"),
            LayoutIssue.Create(ruleId: "VIS001", ruleName: "TextOverflow", severity: Severity.Warning, detail: "Overflow")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("<div class=\"card-header\">Layout Issues</div>"));
        Assert.IsTrue(html.Contains("Visual Analysis (1 issues)"));
    }

    [TestMethod]
    public void Generate_WithControls_IncludesControlsTable()
    {
        var controls = new List<ControlRect>
        {
            new ControlRect("button1", "Button", new System.Drawing.Rectangle(10, 20, 100, 50),
                new System.Drawing.Point(10, 20), new System.Drawing.Size(100, 50),
                DockStyle.Top, AnchorStyles.None, false, new System.Windows.Forms.Padding(),
                0, 0, 0, 0, true, true, "form1", "Form", 1, fontSize: 12f)
        };
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), controls);

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("<table>"));
        Assert.IsTrue(html.Contains("<td><code>button1</code></td>"));
        Assert.IsTrue(html.Contains("<td>Button</td>"));
        Assert.IsTrue(html.Contains("100x50+10+20"));
        Assert.IsTrue(html.Contains("<td>False</td>"));
    }

    [TestMethod]
    public void Generate_WithFixSuggestion_IncludesFixSection()
    {
        var issue = LayoutIssue.CreateWithRegion(
            ruleId: "L001",
            ruleName: "NoOverlaps",
            severity: Severity.Error,
            region: new Rect(10, 20, 100, 50),
            detail: "Buttons overlap",
            fixSuggestion: "Move button to (200, 50)");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains(">FIX: Move button to (200, 50)<"));
    }

    [TestMethod]
    public void Generate_SpecialChars_IncludesEscapedHtml()
    {
        var issue = LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps <test>", severity: Severity.Error, detail: "Check <div> & \"quotes\" 'apostrophe'");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "Form <A>");

        Assert.IsTrue(html.Contains("&lt;div&gt;"));
        Assert.IsTrue(html.Contains("&amp;"));
        Assert.IsTrue(html.Contains("&quot;"));
        Assert.IsTrue(html.Contains("&#39;"));
    }

    [TestMethod]
    public void Generate_WithFilePath_IncludesFileReference()
    {
        var issue = LayoutIssue.CreateForSource(
            ruleId: "L001",
            ruleName: "NoOverlaps",
            severity: Severity.Error,
            filePath: "C:\\project\\form1.cs",
            line: 42,
            detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("form1.cs"));
        Assert.IsTrue(html.Contains("42"));
    }

    [TestMethod]
    public void Generate_WithControlName_IncludesControlRef()
    {
        var issue = LayoutIssue.Create(
            ruleId: "L001",
            ruleName: "NoOverlaps",
            severity: Severity.Error,
            controlName: "btnSubmit",
            detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("@btnSubmit"));
    }

    [TestMethod]
    public void Generate_WithVisualIssues_IncludesVisualSection()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Layout error"),
            LayoutIssue.Create(ruleId: "VIS001", ruleName: "TextOverflow", severity: Severity.Warning, detail: "Text clipped"),
            LayoutIssue.Create(ruleId: "VIS002", ruleName: "LowContrast", severity: Severity.Error, detail: "Low contrast")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains(">Visual Analysis (2 issues)<"));
        Assert.IsTrue(html.Contains("[VIS001]"));
        Assert.IsTrue(html.Contains("[VIS002]"));
    }

    [TestMethod]
    public void Save_CreatesFileWithCorrectContent()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var filePath = Path.Combine(Path.GetTempPath(), $"html_{Guid.NewGuid():N}.html");

        try
        {
            HtmlReporter.Save(report, filePath, "MyForm");

            Assert.IsTrue(File.Exists(filePath));
            var content = File.ReadAllText(filePath);
            Assert.IsTrue(content.Contains("<!DOCTYPE html>"));
            Assert.IsTrue(content.Contains("L001"));
            Assert.IsTrue(content.Contains("NoOverlaps"));
            Assert.IsTrue(content.Contains("Overlap"));
            var size = new FileInfo(filePath).Length;
            Assert.IsTrue(size > 1024);
        }
        finally
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    [TestMethod]
    public void Save_EmptyReport_CreatesFile()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var filePath = Path.Combine(Path.GetTempPath(), $"html_{Guid.NewGuid():N}.html");

        try
        {
            HtmlReporter.Save(report, filePath, "EmptyForm");

            Assert.IsTrue(File.Exists(filePath));
            var content = File.ReadAllText(filePath);
            Assert.IsTrue(content.Contains("<title>Layout Report — EmptyForm</title>"));
        }
        finally
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    [TestMethod]
    public void Generate_ControlWithNullParentName_HandlesGracefully()
    {
        var controls = new List<ControlRect>
        {
            new ControlRect("orphan", "Panel", new System.Drawing.Rectangle(0, 0, 100, 100),
                new System.Drawing.Point(0, 0), new System.Drawing.Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, new System.Windows.Forms.Padding(),
                0, 0, 0, 0, true, true, null, null, 0, fontSize: 0f)
        };
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), controls);

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("<td><code>orphan</code></td>"));
        Assert.IsTrue(html.Contains("<td></td>"));
    }

    [TestMethod]
    public void Generate_ControlWithNullableInfo_HandlesGracefully()
    {
        var controls = new List<ControlRect>
        {
            new ControlRect("test", "Button", new System.Drawing.Rectangle(10, 10, 50, 20),
                new System.Drawing.Point(10, 10), new System.Drawing.Size(50, 20),
                DockStyle.None, AnchorStyles.None, false, new System.Windows.Forms.Padding(),
                0, 0, 0, 0, true, true, "parent", "Form", 1,
                accessibleName: null, accessibleDescription: null, fontSize: 10f)
        };
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), controls);

        var html = HtmlReporter.Generate(report, "MyForm");

        Assert.IsTrue(html.Contains("<!DOCTYPE html>"));
        Assert.IsTrue(html.Contains("</html>"));
    }
}
