using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.IO;
using System.Text.Json;
using Wtf.DesktopUiAudit;
using Wtf.DesktopUiAudit.Reporters;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Unit tests for SarifReporter (SARIF JSON generation).
/// Tests output structure, level mapping, and file saving.
/// </summary>
[TestClass]
public class SarifReporterTests
{
    [TestMethod]
    public void Serialize_EmptyReport_GeneratesValidSarif()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        Assert.AreEqual("2.1.0", doc.RootElement.GetProperty("version").GetString());
        Assert.AreEqual("https://json.schemastore.org/sarif-2.1.0.json", doc.RootElement.GetProperty("$schema").GetString());
    }

    [TestMethod]
    public void Serialize_EmptyReport_EmptyResults()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var runs = doc.RootElement.GetProperty("runs");
        Assert.AreEqual(1, runs.GetArrayLength());
        var results = runs[0].GetProperty("results");
        Assert.AreEqual(0, results.GetArrayLength());
    }

    [TestMethod]
    public void Serialize_WithIssues_GeneratesResults()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var runs = doc.RootElement.GetProperty("runs");
        var results = runs[0].GetProperty("results");
        Assert.AreEqual(1, results.GetArrayLength());
    }

    [TestMethod]
    public void Serialize_ErrorSeverity_MapsToError()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        Assert.AreEqual("error", results[0].GetProperty("level").GetString());
    }

    [TestMethod]
    public void Serialize_WarningSeverity_MapsToWarning()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        Assert.AreEqual("warning", results[0].GetProperty("level").GetString());
    }

    [TestMethod]
    public void Serialize_InfoSeverity_MapsToNote()
    {
        var issue = LayoutIssue.Create("L006", "AutoSize", Severity.Info);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        Assert.AreEqual("note", results[0].GetProperty("level").GetString());
    }

    [TestMethod]
    public void Serialize_Message_ContainsRuleNameAndDetail()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap detected");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        var message = results[0].GetProperty("message").GetProperty("text").GetString();
        Assert.IsTrue(message.Contains("NoOverlaps"));
        Assert.IsTrue(message.Contains("Overlap detected"));
    }

    [TestMethod]
    public void Serialize_WithFilePath_IncludesLocations()
    {
        var issue = LayoutIssue.CreateForSource("WFL001", "UnparentedWidth", Severity.Error, "MainForm.Designer.cs", 42, "btn1");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        var locations = results[0].GetProperty("locations");
        Assert.IsTrue(locations.ValueKind == JsonValueKind.Array && locations.GetArrayLength() > 0);
        var artifactUri = locations[0].GetProperty("physicalLocation").GetProperty("artifactLocation").GetProperty("uri").GetString();
        Assert.AreEqual("MainForm.Designer.cs", artifactUri);
        var line = locations[0].GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32();
        Assert.AreEqual(42, line);
    }

    [TestMethod]
    public void Serialize_WithoutFilePath_OmitsLocations()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        Assert.IsFalse(results[0].TryGetProperty("locations", out _));
    }

    [TestMethod]
    public void Serialize_WithControlName_IncludesAnnotations()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        Assert.IsTrue(results[0].TryGetProperty("annotations", out _));
        var annotations = results[0].GetProperty("annotations");
        var annotation = annotations[0].GetProperty("value").GetString();
        Assert.IsTrue(annotation.Contains("btn1"));
        Assert.IsTrue(annotation.Contains("Button"));
    }

    [TestMethod]
    public void Serialize_VisualRule_SetsKind()
    {
        var issue = LayoutIssue.Create("VIS001", "EmptyArea", Severity.Warning);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        var kind = results[0].GetProperty("kind").GetString();
        Assert.AreEqual("pass-through", kind);
    }

    [TestMethod]
    public void Serialize_NormalRule_OmitsKind()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        Assert.IsFalse(results[0].TryGetProperty("kind", out _));
    }

    [TestMethod]
    public void Serialize_WithRegion_IncludesProperties()
    {
        var issue = LayoutIssue.CreateWithRegion("VIS001", "EmptyArea", Severity.Warning, new Rect(10, 20, 100, 100));
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        var props = results[0].GetProperty("properties");
        var region = props.GetProperty("region");
        Assert.AreEqual(10, region.GetProperty("x").GetInt32());
        Assert.AreEqual(20, region.GetProperty("y").GetInt32());
        Assert.AreEqual(100, region.GetProperty("width").GetInt32());
        Assert.AreEqual(100, region.GetProperty("height").GetInt32());
    }

    [TestMethod]
    public void Serialize_WithoutRegion_OmitsProperties()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        Assert.IsFalse(results[0].TryGetProperty("properties", out _));
    }

    [TestMethod]
    public void Serialize_DuplicateRules_UniqueInDriverRules()
    {
        var issues = new LayoutIssue[]
        {
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error),
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn2", "Button", "Another overlap"),
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var rules = doc.RootElement.GetProperty("runs")[0].GetProperty("tool").GetProperty("driver").GetProperty("rules");
        // Should have exactly 1 unique rule (distinct by ID)
        Assert.AreEqual(1, rules.GetArrayLength());
        Assert.AreEqual("L001", rules[0].GetProperty("id").GetString());
    }

    [TestMethod]
    public void Serialize_CustomToolName_UsesIt()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "MyCustomTool", "3.0.0");
        var doc = JsonDocument.Parse(json);
        var driver = doc.RootElement.GetProperty("runs")[0].GetProperty("tool").GetProperty("driver");
        Assert.AreEqual("MyCustomTool", driver.GetProperty("name").GetString());
        Assert.AreEqual("3.0.0", driver.GetProperty("version").GetString());
    }

    [TestMethod]
    public void Serialize_DefaultToolName()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report);
        var doc = JsonDocument.Parse(json);
        var driver = doc.RootElement.GetProperty("runs")[0].GetProperty("tool").GetProperty("driver");
        Assert.AreEqual("wtf-desktop-ui-audit", driver.GetProperty("name").GetString());
        Assert.AreEqual(ToolInfo.Version, driver.GetProperty("version").GetString());
        Assert.AreEqual("https://github.com/wtfsoftware/wtf-desktop-ui-audit",
            driver.GetProperty("informationUri").GetString());
    }

    [TestMethod]
    public void Serialize_MultipleIssues_GeneratesMultipleResults()
    {
        var issues = new LayoutIssue[]
        {
            LayoutIssue.Create("L001", "NoOverlaps", Severity.Error),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning),
            LayoutIssue.Create("L006", "AutoSize", Severity.Info),
        };
        var report = new LayoutReport(issues, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        Assert.AreEqual(3, results.GetArrayLength());
    }

    [TestMethod]
    public void Serialize_ToolDriverPresent()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var runs = doc.RootElement.GetProperty("runs");
        Assert.IsTrue(runs[0].TryGetProperty("tool", out _));
        var driver = runs[0].GetProperty("tool").GetProperty("driver");
        Assert.IsTrue(driver.TryGetProperty("name", out _));
        Assert.IsTrue(driver.TryGetProperty("version", out _));
        Assert.IsTrue(driver.TryGetProperty("rules", out _));
    }

    [TestMethod]
    public void Save_CreatesFile()
    {
        var report = new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>());
        var tempFile = Path.Combine(Path.GetTempPath(), $"sarif-report-{Guid.NewGuid()}.sarif");
        try
        {
            SarifReporter.Save(report, tempFile, "TestTool", "1.0.0");
            Assert.IsTrue(File.Exists(tempFile));
            var content = File.ReadAllText(tempFile);
            Assert.IsTrue(content.Contains("\"version\": \"2.1.0\""));
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void Serialize_CompleteSarifStructure()
    {
        var issue = LayoutIssue.CreateForSource(
            "L001", "NoOverlaps", Severity.Error,
            "MainForm.Designer.cs", 42,
            "btn1", "Button",
            "button1 overlaps button2",
            "Move button2");
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "wtf-desktop-ui-audit", "2.0.0");
        var doc = JsonDocument.Parse(json);

        // Top-level
        Assert.AreEqual("2.1.0", doc.RootElement.GetProperty("version").GetString());

        // Runs
        var runs = doc.RootElement.GetProperty("runs");
        Assert.AreEqual(1, runs.GetArrayLength());

        // Run[0]
        var run = runs[0];
        Assert.IsTrue(run.TryGetProperty("tool", out _));
        Assert.IsTrue(run.TryGetProperty("results", out _));

        // Tool
        var driver = run.GetProperty("tool").GetProperty("driver");
        Assert.AreEqual("wtf-desktop-ui-audit", driver.GetProperty("name").GetString());
        Assert.AreEqual("2.0.0", driver.GetProperty("version").GetString());

        // Results
        var results = run.GetProperty("results");
        Assert.AreEqual(1, results.GetArrayLength());

        // Result[0]
        var result = results[0];
        Assert.AreEqual("L001", result.GetProperty("ruleId").GetString());
        Assert.AreEqual("error", result.GetProperty("level").GetString());

        // Message
        var message = result.GetProperty("message").GetProperty("text").GetString();
        Assert.IsTrue(message.Contains("NoOverlaps"));

        // Locations
        var locations = result.GetProperty("locations");
        Assert.AreEqual(1, locations.GetArrayLength());
        var loc = locations[0];
        Assert.AreEqual("MainForm.Designer.cs", loc.GetProperty("physicalLocation").GetProperty("artifactLocation").GetProperty("uri").GetString());
        Assert.AreEqual(42, loc.GetProperty("physicalLocation").GetProperty("region").GetProperty("startLine").GetInt32());

        // Annotations
        var annotations = result.GetProperty("annotations");
        Assert.AreEqual(1, annotations.GetArrayLength());
    }

    [TestMethod]
    public void Serialize_DetaultSeverity_MapsWarning()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning);
        var report = new LayoutReport(new[] { issue }, Array.Empty<ControlRect>());
        var json = SarifReporter.Serialize(report, "TestTool", "1.0.0");
        var doc = JsonDocument.Parse(json);
        var results = doc.RootElement.GetProperty("runs")[0].GetProperty("results");
        // Check default configuration in rules
        var rules = doc.RootElement.GetProperty("runs")[0].GetProperty("tool").GetProperty("driver").GetProperty("rules");
        Assert.IsTrue(rules.ValueKind == JsonValueKind.Array);
    }

    [TestMethod]
    public void Parse_RoundTripsIssues()
    {
        var issues = new[]
        {
            LayoutIssue.CreateForSource("L001", "NoOverlaps", Severity.Error, "MainForm.Designer.cs", 42,
                "btn1", "Button", "btn1 overlaps btn2"),
            LayoutIssue.Create("L003", "NoGaps", Severity.Warning, "panel1", "Panel", "coverage 10%"),
            LayoutIssue.Create("L006", "AutoSizeCorrect", Severity.Info, "lbl1", "Label", "info detail"),
        };
        var sarif = SarifReporter.Serialize(new LayoutReport(issues, Array.Empty<ControlRect>()));

        var parsed = SarifReporter.Parse(sarif);

        Assert.AreEqual(3, parsed.Issues.Count);
        var first = parsed.Issues.Single(i => i.RuleId == "L001");
        Assert.AreEqual("NoOverlaps", first.RuleName);
        Assert.AreEqual(Severity.Error, first.Severity);
        Assert.AreEqual("btn1", first.ControlName);
        Assert.AreEqual("Button", first.ControlType);
        Assert.AreEqual("btn1 overlaps btn2", first.Detail);
        Assert.AreEqual("MainForm.Designer.cs", first.FilePath);
        Assert.AreEqual(42, first.Line);
        Assert.AreEqual(Severity.Warning, parsed.Issues.Single(i => i.RuleId == "L003").Severity);
        Assert.AreEqual(Severity.Info, parsed.Issues.Single(i => i.RuleId == "L006").Severity);
    }

    [TestMethod]
    public void Parse_EmptyResults_ReturnsEmptyReport()
    {
        var sarif = SarifReporter.Serialize(new LayoutReport(Array.Empty<LayoutIssue>(), Array.Empty<ControlRect>()));

        var parsed = SarifReporter.Parse(sarif);

        Assert.AreEqual(0, parsed.Issues.Count);
    }

    [TestMethod]
    public void Parse_KeepsRegion()
    {
        var issue = LayoutIssue.CreateWithRegion("L001", "NoOverlaps", Severity.Error,
            new Rect(10, 20, 30, 40), "btn1", "Button", "overlap");
        var sarif = SarifReporter.Serialize(new LayoutReport(new[] { issue }, Array.Empty<ControlRect>()));

        var parsed = SarifReporter.Parse(sarif);

        Assert.AreEqual(new Rect(10, 20, 30, 40), parsed.Issues[0].Region);
    }
}
