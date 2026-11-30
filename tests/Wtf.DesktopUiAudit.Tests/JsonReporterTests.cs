using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using Wtf.DesktopUiAudit;
using Wtf.DesktopUiAudit.Reporters;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// JsonReporter: Tests for JSON serialization, parsing, and round-trip.
/// </summary>
[TestClass]
public class JsonReporterTests
{
    [TestMethod]
    public void Serialize_EmptyReport_ReturnsValidJson()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(report, "MyForm");

        var root = JsonNode.Parse(json);
        Assert.IsNotNull(root);
        Assert.AreEqual("MyForm", root!["formName"]!.GetValue<string>());
        Assert.AreEqual(0, root["totalCount"]!.GetValue<int>());
        Assert.AreEqual(0, root["errorCount"]!.GetValue<int>());
        Assert.AreEqual(0, root["warningCount"]!.GetValue<int>());
        Assert.AreEqual(0, root["infoCount"]!.GetValue<int>());
        Assert.IsTrue(root["isPass"]!.GetValue<bool>());
    }

    /// <summary>
    /// report.json carries the tool identity: brand plus the version of the assembly that
    /// wrote it, so a stored report can always be traced back to the build that gated on it.
    /// </summary>
    [TestMethod]
    public void Serialize_StampsToolIdentity()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        var root = JsonNode.Parse(JsonReporter.Serialize(report, "MyForm"));

        Assert.AreEqual("wtf-desktop-ui-audit", root!["tool"]!.GetValue<string>());
        var version = root["toolVersion"]!.GetValue<string>();
        Assert.AreEqual(ToolInfo.Version, version);
        Assert.IsTrue(System.Text.RegularExpressions.Regex.IsMatch(version, @"^\d+\.\d+\.\d+$"),
            $"toolVersion must be Major.Minor.Build, got '{version}'");
    }

    [TestMethod]
    public void Serialize_WithIssues_IncludesIssueDetails()
    {
        var issue = LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Buttons overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(report, "MyForm");
        var root = JsonNode.Parse(json);

        var issues = root!["issues"]!.AsArray();
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("L001", issues[0]["ruleId"]!.GetValue<string>());
        Assert.AreEqual("NoOverlaps", issues[0]["ruleName"]!.GetValue<string>());
        Assert.AreEqual("error", issues[0]["severity"]!.GetValue<string>());
        Assert.AreEqual("Buttons overlap", issues[0]["detail"]!.GetValue<string>());
    }

    [TestMethod]
    public void Serialize_WithControlName_IncludesInIssue()
    {
        var issue = LayoutIssue.Create(
            ruleId: "L001",
            ruleName: "NoOverlaps",
            severity: Severity.Error,
            controlName: "btnSubmit",
            detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(report, "MyForm");
        var root = JsonNode.Parse(json);

        var ctrl = root!["issues"]![0]["controlName"]!.GetValue<string>();
        Assert.AreEqual("btnSubmit", ctrl);
    }

    [TestMethod]
    public void Serialize_WithRegion_IncludesRegionData()
    {
        var issue = LayoutIssue.CreateWithRegion(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, region: new Wtf.DesktopUiAudit.Rect(10, 20, 100, 50), detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(report, "MyForm");
        var root = JsonNode.Parse(json);

        var region = root!["issues"]![0]["region"]!;
        Assert.AreEqual(10, region["x"]!.GetValue<int>());
        Assert.AreEqual(20, region["y"]!.GetValue<int>());
        Assert.AreEqual(100, region["width"]!.GetValue<int>());
        Assert.AreEqual(50, region["height"]!.GetValue<int>());
    }

    [TestMethod]
    public void Serialize_WithVisualIssues_IncludesVisualAnalysisSection()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Layout error"),
            LayoutIssue.Create(ruleId: "VIS001", ruleName: "TextOverflow", severity: Severity.Warning, detail: "Text clipped"),
            LayoutIssue.Create(ruleId: "VIS002", ruleName: "LowContrast", severity: Severity.Error, detail: "Low contrast")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(report, "MyForm");
        var root = JsonNode.Parse(json);

        Assert.IsNotNull(root["visualAnalysis"]);
        var va = root["visualAnalysis"]!;
        Assert.IsTrue(va["enabled"]!.GetValue<bool>());
        Assert.AreEqual(2, va["issueCount"]!.GetValue<int>());
        Assert.AreEqual(1, va["errorCount"]!.GetValue<int>());
        Assert.AreEqual(1, va["warningCount"]!.GetValue<int>());
        Assert.AreEqual(0, va["infoCount"]!.GetValue<int>());
    }

    [TestMethod]
    public void Serialize_Controls_IncludedInOutput()
    {
        var controls = new List<ControlRect>
        {
            new ControlRect("button1", "Button", new System.Drawing.Rectangle(10, 20, 100, 50),
                new System.Drawing.Point(10, 20), new System.Drawing.Size(100, 50),
                DockStyle.Top, AnchorStyles.None, false, new System.Windows.Forms.Padding(),
                0, 0, 0, 0, true, true, "form1", "Form", 1, fontSize: 12f)
        };
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), controls);

        var json = JsonReporter.Serialize(report, "MyForm");
        var root = JsonNode.Parse(json);

        var ctrlList = root!["controls"]!.AsArray();
        Assert.AreEqual(1, ctrlList.Count);
        Assert.AreEqual("button1", ctrlList[0]["name"]!.GetValue<string>());
        Assert.AreEqual("Button", ctrlList[0]["type"]!.GetValue<string>());
        Assert.AreEqual(10, ctrlList[0]["bounds"]["x"]!.GetValue<int>());
        Assert.AreEqual(20, ctrlList[0]["bounds"]["y"]!.GetValue<int>());
        Assert.AreEqual(100, ctrlList[0]["bounds"]["width"]!.GetValue<int>());
        Assert.AreEqual(50, ctrlList[0]["bounds"]["height"]!.GetValue<int>());
        Assert.AreEqual("Top", ctrlList[0]["dock"]!.GetValue<string>());
        Assert.IsFalse(ctrlList[0]["autoSize"]!.GetValue<bool>());
    }

    [TestMethod]
    public void Serialize_CamelCasePropertyNames()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(report, "MyForm");

        Assert.IsTrue(json.Contains("\"formName\""));
        Assert.IsTrue(json.Contains("\"totalCount\""));
        Assert.IsTrue(json.Contains("\"errorCount\""));
        Assert.IsTrue(json.Contains("\"controlCount\""));
        Assert.IsFalse(json.Contains("\"FormName\""));
    }

    [TestMethod]
    public void Parse_EmptyJsonReport_ReturnsValidReport()
    {
        var json = @"{
            ""formName"": ""MyForm"",
            ""totalCount"": 0,
            ""errorCount"": 0,
            ""warningCount"": 0,
            ""infoCount"": 0,
            ""isPass"": true,
            ""controlCount"": 0,
            ""issues"": [],
            ""controls"": []
        }";

        var report = JsonReporter.Parse(json);

        Assert.AreEqual(0, report.Issues.Count);
        Assert.IsTrue(report.IsPass);
    }

    [TestMethod]
    public void Parse_WithIssues_ReturnsCorrectIssues()
    {
        var json = @"{
            ""formName"": ""MyForm"",
            ""totalCount"": 1,
            ""errorCount"": 1,
            ""warningCount"": 0,
            ""infoCount"": 0,
            ""isPass"": false,
            ""controlCount"": 0,
            ""issues"": [{
                ""ruleId"": ""L001"",
                ""ruleName"": ""NoOverlaps"",
                ""severity"": ""error"",
                ""detail"": ""Buttons overlap"",
                ""controlName"": ""btnSubmit"",
                ""region"": { ""x"": 10, ""y"": 20, ""width"": 100, ""height"": 50 }
            }],
            ""controls"": []
        }";

        var report = JsonReporter.Parse(json);

        Assert.AreEqual(1, report.Issues.Count);
        Assert.AreEqual("L001", report.Issues[0].RuleId);
        Assert.AreEqual("NoOverlaps", report.Issues[0].RuleName);
        Assert.AreEqual(Severity.Error, report.Issues[0].Severity);
        Assert.AreEqual("Buttons overlap", report.Issues[0].Detail);
        Assert.AreEqual("btnSubmit", report.Issues[0].ControlName);
    }

    [TestMethod]
    public void Parse_WithControls_ReturnsCorrectControls()
    {
        var json = @"{
            ""formName"": ""MyForm"",
            ""totalCount"": 0,
            ""errorCount"": 0,
            ""warningCount"": 0,
            ""infoCount"": 0,
            ""isPass"": true,
            ""controlCount"": 1,
            ""issues"": [],
            ""controls"": [{
                ""name"": ""button1"",
                ""type"": ""Button"",
                ""bounds"": { ""x"": 10, ""y"": 20, ""width"": 100, ""height"": 50 },
                ""dock"": ""Top"",
                ""anchor"": ""Top, Left"",
                ""autoSize"": false,
                ""visible"": true,
                ""depth"": 1,
                ""parentName"": ""form1"",
                ""text"": ""Click me"",
                ""fontSize"": 12,
                ""tabStop"": true,
                ""enabled"": true,
                ""marginRight"": 5,
                ""marginBottom"": 10
            }]
        }";

        var report = JsonReporter.Parse(json);

        Assert.AreEqual(1, report.Controls.Count);
        Assert.AreEqual("button1", report.Controls[0].Name);
        Assert.AreEqual("Button", report.Controls[0].Type);
        Assert.AreEqual(DockStyle.Top, report.Controls[0].Dock);
        Assert.IsFalse(report.Controls[0].AutoSize);
    }

    [TestMethod]
    public void Parse_WithVisualAnalysis_ReturnsVisualIssues()
    {
        var json = @"{
            ""formName"": ""MyForm"",
            ""totalCount"": 1,
            ""errorCount"": 0,
            ""warningCount"": 0,
            ""infoCount"": 1,
            ""isPass"": true,
            ""controlCount"": 0,
            ""issues"": [{
                ""ruleId"": ""VIS001"",
                ""ruleName"": ""TextOverflow"",
                ""severity"": ""info"",
                ""detail"": ""Text clipped""
            }],
            ""controls"": [],
            ""visualAnalysis"": {
                ""enabled"": true,
                ""issueCount"": 1,
                ""errorCount"": 0,
                ""warningCount"": 0,
                ""infoCount"": 1,
                ""issues"": [{
                    ""ruleId"": ""VIS001"",
                    ""ruleName"": ""TextOverflow"",
                    ""severity"": ""info"",
                    ""detail"": ""Text clipped""
                }]
            }
        }";

        var report = JsonReporter.Parse(json);

        Assert.AreEqual(1, report.Issues.Count);
        Assert.IsTrue(report.Issues[0].RuleId.StartsWith("VIS", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void Parse_MalformedJson_ThrowsJsonException()
    {
        var json = "this is not valid json {{{";

        Assert.ThrowsException<System.Text.Json.JsonException>(() => JsonReporter.Parse(json));
    }

    [TestMethod]
    public void Parse_NullJson_ThrowsArgumentNullException()
    {
        Assert.ThrowsException<ArgumentNullException>(() => JsonReporter.Parse(null!));
    }

    [TestMethod]
    public void Serialize_RoundTrip_PreservesIssueData()
    {
        var originalIssues = new List<LayoutIssue>
        {
            LayoutIssue.CreateForSource(
                ruleId: "L001",
                ruleName: "NoOverlaps",
                severity: Severity.Error,
                filePath: "Form1.cs",
                line: 42,
                controlName: "btnSubmit",
                detail: "Buttons overlap")
        };
        var originalReport = new LayoutReport(originalIssues, Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(originalReport, "MyForm");
        var parsed = JsonReporter.Parse(json);

        Assert.AreEqual(1, parsed.Issues.Count);
        Assert.AreEqual("L001", parsed.Issues[0].RuleId);
        Assert.AreEqual("NoOverlaps", parsed.Issues[0].RuleName);
        Assert.AreEqual(Severity.Error, parsed.Issues[0].Severity);
        Assert.AreEqual("Form1.cs", parsed.Issues[0].FilePath);
        Assert.AreEqual(42, parsed.Issues[0].Line);
        Assert.AreEqual("btnSubmit", parsed.Issues[0].ControlName);
        Assert.AreEqual("Buttons overlap", parsed.Issues[0].Detail);
    }

    [TestMethod]
    public void Serialize_RoundTrip_PreservesControlData()
    {
        var controls = new List<ControlRect>
        {
            new ControlRect("button1", "Button", new System.Drawing.Rectangle(10, 20, 100, 50),
                new System.Drawing.Point(10, 20), new System.Drawing.Size(100, 50),
                System.Windows.Forms.DockStyle.Top, System.Windows.Forms.AnchorStyles.None, true, new System.Windows.Forms.Padding(),
                0, 0, 0, 0, true, true, "form1", "Form", 1, fontSize: 12f)
        };
        var originalReport = new LayoutReport(Enumerable.Empty<LayoutIssue>(), controls);

        var json = JsonReporter.Serialize(originalReport, "MyForm");
        var parsed = JsonReporter.Parse(json);

        Assert.AreEqual(1, parsed.Controls.Count);
        Assert.AreEqual("button1", parsed.Controls[0].Name);
        Assert.AreEqual("Button", parsed.Controls[0].Type);
        Assert.AreEqual("form1", parsed.Controls[0].ParentName);
        Assert.AreEqual(1, parsed.Controls[0].Depth);
        Assert.IsTrue(parsed.Controls[0].Visible);
    }

    [TestMethod]
    public void Serialize_RoundTrip_PreservesVisualAnalysisData()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "VIS001", ruleName: "TextOverflow", severity: Severity.Warning, detail: "Text clipped")
        };
        var originalReport = new LayoutReport(issues, Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(originalReport, "MyForm");
        var parsed = JsonReporter.Parse(json);

        Assert.AreEqual(1, parsed.Issues.Count);
        Assert.IsTrue(parsed.Issues[0].RuleId.StartsWith("VIS", StringComparison.OrdinalIgnoreCase));
        Assert.AreEqual("TextOverflow", parsed.Issues[0].RuleName);
        Assert.AreEqual(Severity.Warning, parsed.Issues[0].Severity);
    }

    [TestMethod]
    public void Parse_NullValues_UsesFallbackDefaults()
    {
        var json = @"{
            ""formName"": ""MyForm"",
            ""totalCount"": 1,
            ""errorCount"": 1,
            ""warningCount"": 0,
            ""infoCount"": 0,
            ""isPass"": false,
            ""controlCount"": 0,
            ""issues"": [{
                ""ruleId"": null,
                ""ruleName"": null,
                ""severity"": null,
                ""detail"": null,
                ""region"": null
            }],
            ""controls"": []
        }";

        var report = JsonReporter.Parse(json);

        Assert.AreEqual("", report.Issues[0].RuleId);
        Assert.AreEqual("", report.Issues[0].RuleName);
        Assert.AreEqual(Severity.Info, report.Issues[0].Severity);
        Assert.AreEqual("", report.Issues[0].Detail);
    }

    [TestMethod]
    public void Save_CreatesFileWithCorrectJson()
    {
        var issue = LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());
        var filePath = Path.Combine(Path.GetTempPath(), $"json_{Guid.NewGuid():N}.json");

        try
        {
            JsonReporter.Save(report, filePath, "MyForm");

            Assert.IsTrue(File.Exists(filePath));
            var content = File.ReadAllText(filePath);
            var root = JsonNode.Parse(content);
            Assert.AreEqual("MyForm", root!["formName"]!.GetValue<string>());
            Assert.AreEqual(1, root["totalCount"]!.GetValue<int>());
            Assert.AreEqual(1, root["issues"]!.AsArray().Count);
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
        var filePath = Path.Combine(Path.GetTempPath(), $"json_{Guid.NewGuid():N}.json");

        try
        {
            JsonReporter.Save(report, filePath, "EmptyForm");

            Assert.IsTrue(File.Exists(filePath));
            var content = File.ReadAllText(filePath);
            var root = JsonNode.Parse(content);
            Assert.AreEqual("EmptyForm", root!["formName"]!.GetValue<string>());
        }
        finally
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    [TestMethod]
    public void Serialize_FullReport_AllCountsCorrect()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Error1"),
            LayoutIssue.Create(ruleId: "L002", ruleName: "NoClipping", severity: Severity.Error, detail: "Error2"),
            LayoutIssue.Create(ruleId: "L003", ruleName: "NoGaps", severity: Severity.Warning, detail: "Warning1"),
            LayoutIssue.Create(ruleId: "L004", ruleName: "AutoResize", severity: Severity.Warning, detail: "Warning2"),
            LayoutIssue.Create(ruleId: "L005", ruleName: "MinSize", severity: Severity.Info, detail: "Info1"),
            LayoutIssue.Create(ruleId: "L006", ruleName: "DockOrder", severity: Severity.Info, detail: "Info2")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(report, "MultiForm");
        var root = JsonNode.Parse(json);

        Assert.AreEqual(6, root!["totalCount"]!.GetValue<int>());
        Assert.AreEqual(2, root["errorCount"]!.GetValue<int>());
        Assert.AreEqual(2, root["warningCount"]!.GetValue<int>());
        Assert.AreEqual(2, root["infoCount"]!.GetValue<int>());
        Assert.IsFalse(root["isPass"]!.GetValue<bool>());
    }

    [TestMethod]
    public void Serialize_PassReport_IsPassTrue()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "AutoResize", severity: Severity.Info, detail: "Info only")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(report, "MyForm");
        var root = JsonNode.Parse(json);

        Assert.IsTrue(root!["isPass"]!.GetValue<bool>());
    }

    [TestMethod]
    public void Parse_WithNullableLine_IncludesLine()
    {
        var json = @"{
            ""formName"": ""MyForm"",
            ""totalCount"": 1,
            ""errorCount"": 1,
            ""warningCount"": 0,
            ""infoCount"": 0,
            ""isPass"": false,
            ""controlCount"": 0,
            ""issues"": [{
                ""ruleId"": ""L001"",
                ""ruleName"": ""NoOverlaps"",
                ""severity"": ""error"",
                ""detail"": ""Overlap"",
                ""filePath"": ""Form1.cs"",
                ""line"": 42
            }],
            ""controls"": []
        }";

        var report = JsonReporter.Parse(json);

        Assert.AreEqual("Form1.cs", report.Issues[0].FilePath);
        Assert.AreEqual(42, report.Issues[0].Line);
    }

    [TestMethod]
    public void Parse_WithNullLine_UseDefault()
    {
        var json = @"{
            ""formName"": ""MyForm"",
            ""totalCount"": 1,
            ""errorCount"": 1,
            ""warningCount"": 0,
            ""infoCount"": 0,
            ""isPass"": false,
            ""controlCount"": 0,
            ""issues"": [{
                ""ruleId"": ""L001"",
                ""ruleName"": ""NoOverlaps"",
                ""severity"": ""error"",
                ""detail"": ""Overlap""
            }],
            ""controls"": []
        }";

        var report = JsonReporter.Parse(json);

        Assert.IsNull(report.Issues[0].Line);
    }

    [TestMethod]
    public void Serialize_FixSuggestion_IncludedInOutput()
    {
        var issue = LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap", fixSuggestion: "Move button right by 50px");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = JsonReporter.Serialize(report, "MyForm");

        Assert.IsTrue(json.Contains("fixSuggestion"));
        Assert.IsTrue(json.Contains("Move button right by 50px"));
    }
}
