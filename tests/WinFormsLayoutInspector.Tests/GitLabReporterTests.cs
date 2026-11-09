using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Reporters;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// GitLabReporter: Tests for GitLab CI/CD annotation output.
/// </summary>
[TestClass]
public class GitLabReporterTests
{
    [TestMethod]
    public void Serialize_EmptyReport_ReturnsValidJson()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);

        var root = JsonNode.Parse(json);
        Assert.IsNotNull(root);
        Assert.AreEqual("1.0", root!["version"]!.GetValue<string>());
        Assert.IsNotNull(root["tools"]);
        Assert.AreEqual("WinFormsLayoutInspector", root["tools"]!["name"]!.GetValue<string>());
        Assert.AreEqual("2.0.0", root["tools"]!["version"]!.GetValue<string>());
        Assert.AreEqual(0, root["issues"]!.AsArray().Count);
    }

    [TestMethod]
    public void Serialize_SingleError_IssueMappedToCritical()
    {
        var issue = LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Buttons overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);
        var root = JsonNode.Parse(json);

        var issues = root!["issues"]!.AsArray();
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("critical", issues[0]["severity"]!.GetValue<string>());
        Assert.IsTrue(issues[0]["description"]!.GetValue<string>().Contains("L001"));
        Assert.IsTrue(issues[0]["description"]!.GetValue<string>().Contains("Buttons overlap"));
    }

    [TestMethod]
    public void Serialize_SingleWarning_IssueMappedToMinor()
    {
        var issue = LayoutIssue.Create(ruleId: "L002", ruleName: "NoClipping", severity: Severity.Warning, detail: "Control clipped");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);
        var root = JsonNode.Parse(json);

        var issues = root!["issues"]!.AsArray();
        Assert.AreEqual("minor", issues[0]["severity"]!.GetValue<string>());
    }

    [TestMethod]
    public void Serialize_SingleInfo_IssueMappedToInfo()
    {
        var issue = LayoutIssue.Create(ruleId: "L003", ruleName: "NoGaps", severity: Severity.Info, detail: "Minor gap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);
        var root = JsonNode.Parse(json);

        var issues = root!["issues"]!.AsArray();
        Assert.AreEqual("info", issues[0]["severity"]!.GetValue<string>());
    }

    [TestMethod]
    public void Serialize_WithFilePath_IncludesLocationPath()
    {
        var issue = LayoutIssue.CreateForSource(
            ruleId: "L001",
            ruleName: "NoOverlaps",
            severity: Severity.Error,
            filePath: "C:\\project\\Form1.cs",
            line: 42,
            detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);
        var root = JsonNode.Parse(json);

        var location = root!["issues"]![0]["location"]!;
        Assert.AreEqual("C:\\project\\Form1.cs", location["path"]!.GetValue<string>());
        Assert.AreEqual(42, location["line"]!.GetValue<int>());
    }

    [TestMethod]
    public void Serialize_WithControlName_IncludesInDescription()
    {
        var issue = LayoutIssue.Create(
            ruleId: "L001",
            ruleName: "NoOverlaps",
            severity: Severity.Error,
            controlName: "btnSubmit",
            controlType: "Button",
            detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);
        var root = JsonNode.Parse(json);

        var desc = root!["issues"]![0]["description"]!.GetValue<string>();
        Assert.IsTrue(desc.Contains("Control: btnSubmit"));
        Assert.IsTrue(desc.Contains("(Button)"));
    }

    [TestMethod]
    public void Serialize_WithRegion_IncludesRegionInDescription()
    {
        var issue = LayoutIssue.CreateWithRegion(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, region: new WinFormsLayoutInspector.Rect(10, 20, 100, 50), detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);
        var root = JsonNode.Parse(json);

        var desc = root!["issues"]![0]["description"]!.GetValue<string>();
        Assert.IsTrue(desc.Contains("Region: [10,20,100x50]"));
    }

    [TestMethod]
    public void Serialize_WithNullFilePath_UsesUnknownCs()
    {
        var issue = LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);
        var root = JsonNode.Parse(json);

        var location = root!["issues"]![0]["location"]!;
        Assert.AreEqual("unknown.cs", location["path"]!.GetValue<string>());
        Assert.AreEqual(0, location["line"]!.GetValue<int>());
    }

    [TestMethod]
    public void Serialize_MultipleIssues_AllIncluded()
    {
        var issues = new List<LayoutIssue>
        {
            LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Error"),
            LayoutIssue.Create(ruleId: "L002", ruleName: "NoClipping", severity: Severity.Warning, detail: "Warning"),
            LayoutIssue.Create(ruleId: "L003", ruleName: "NoGaps", severity: Severity.Info, detail: "Info")
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);
        var root = JsonNode.Parse(json);

        var issueArray = root!["issues"]!.AsArray();
        Assert.AreEqual(3, issueArray.Count);
    }

    [TestMethod]
    public void Serialize_WithCustomToolName_UsesProvidedName()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report, "CustomTool", "3.1.4");

        var root = JsonNode.Parse(json);
        Assert.AreEqual("CustomTool", root!["tools"]!["name"]!.GetValue<string>());
        Assert.AreEqual("3.1.4", root["tools"]!["version"]!.GetValue<string>());
    }

    [TestMethod]
    public void Serialize_FingerPrint_IncludesRuleId()
    {
        var issue = LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);
        var root = JsonNode.Parse(json);

        var fp = root!["issues"]![0]["fingerprint"]!.GetValue<string>();
        Assert.IsTrue(fp.Contains("L001"));
    }

    [TestMethod]
    public void Save_CreatesFileWithCorrectContent()
    {
        var issue = LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "Overlap");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());
        var filePath = Path.Combine(Path.GetTempPath(), $"gitlab_{Guid.NewGuid():N}.json");

        try
        {
            GitLabReporter.Save(report, filePath, "MyTool", "1.0.0");

            Assert.IsTrue(File.Exists(filePath));
            var content = File.ReadAllText(filePath);
            var root = JsonNode.Parse(content);
            Assert.AreEqual("1.0", root!["version"]!.GetValue<string>());
            Assert.AreEqual("MyTool", root["tools"]!["name"]!.GetValue<string>());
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
        var filePath = Path.Combine(Path.GetTempPath(), $"gitlab_{Guid.NewGuid():N}.json");

        try
        {
            GitLabReporter.Save(report, filePath);

            Assert.IsTrue(File.Exists(filePath));
            var content = File.ReadAllText(filePath);
            var root = JsonNode.Parse(content);
            Assert.AreEqual(0, root!["issues"]!.AsArray().Count);
        }
        finally
        {
            if (File.Exists(filePath))
                File.Delete(filePath);
        }
    }

    [TestMethod]
    public void Serialize_DefaultToolNameAndVersion()
    {
        var report = new LayoutReport(Enumerable.Empty<LayoutIssue>(), Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);

        var root = JsonNode.Parse(json);
        Assert.AreEqual("WinFormsLayoutInspector", root!["tools"]!["name"]!.GetValue<string>());
        Assert.AreEqual("2.0.0", root["tools"]!["version"]!.GetValue<string>());
    }

    [TestMethod]
    public void Serialize_NullControlName_FingerprintHandlesGracefully()
    {
        var issue = LayoutIssue.Create(ruleId: "L001", ruleName: "NoOverlaps", severity: Severity.Error, detail: "No name");
        var report = new LayoutReport(new List<LayoutIssue> { issue }, Array.Empty<ControlRect>());

        var json = GitLabReporter.Serialize(report);
        var root = JsonNode.Parse(json);

        var fp = root!["issues"]![0]["fingerprint"]!.GetValue<string>();
        Assert.IsTrue(fp.Contains("L001"));
    }
}
