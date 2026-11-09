using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// VIS007 variant: Tests for VisionQaJsonParser.
/// Parses vision model JSON responses into VisualIssue lists.
/// </summary>
[TestClass]
public class VisionQaJsonParserTests
{
    [TestMethod]
    public void ParseIssues_EmptyString_ReturnsEmpty()
    {
        var result = VisionQaJsonParser.ParseIssues("");
        CollectionAssert.AreEqual(Array.Empty<VisualIssue>(), result);
    }

    [TestMethod]
    public void ParseIssues_Whitespace_ReturnsEmpty()
    {
        var result = VisionQaJsonParser.ParseIssues("   \n  \t  ");
        CollectionAssert.AreEqual(Array.Empty<VisualIssue>(), result);
    }

    [TestMethod]
    public void ParseIssues_NotJsonObject_ReturnsEmpty()
    {
        var result = VisionQaJsonParser.ParseIssues("[1,2,3]");
        CollectionAssert.AreEqual(Array.Empty<VisualIssue>(), result);
    }

    [TestMethod]
    public void ParseIssues_MissingIssuesKey_ReturnsEmpty()
    {
        var json = "{\"data\": []}";
        var result = VisionQaJsonParser.ParseIssues(json);
        CollectionAssert.AreEqual(Array.Empty<VisualIssue>(), result);
    }

    [TestMethod]
    public void ParseIssues_NullIssuesKey_ReturnsEmpty()
    {
        var json = "{\"issues\": null}";
        var result = VisionQaJsonParser.ParseIssues(json);
        CollectionAssert.AreEqual(Array.Empty<VisualIssue>(), result);
    }

    [TestMethod]
    public void ParseIssues_EmptyIssuesArray_ReturnsEmpty()
    {
        var json = "{\"issues\": []}";
        var result = VisionQaJsonParser.ParseIssues(json);
        CollectionAssert.AreEqual(Array.Empty<VisualIssue>(), result);
    }

    [TestMethod]
    public void ParseIssues_SingleOverlapIssue_CreatesIssue()
    {
        var json = "{\"issues\": [{\"type\": \"overlap\", \"severity\": \"error\", \"detail\": \"Two buttons overlap\"}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        var issue = result[0];
        Assert.AreEqual("VIS007", issue.RuleId);
        Assert.AreEqual(Severity.Error, issue.Severity);
        Assert.AreEqual("Two buttons overlap", issue.Detail);
        Assert.IsTrue(issue.Metadata.ContainsKey("type"));
        Assert.AreEqual("overlap", issue.Metadata["type"]);
    }

    [TestMethod]
    public void ParseIssues_SingleClippingIssue_UsesDefaultRuleId()
    {
        var json = "{\"issues\": [{\"type\": \"clipping\", \"severity\": \"warning\"}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("VIS007", result[0].RuleId);
        Assert.AreEqual(Severity.Warning, result[0].Severity);
    }

    [TestMethod]
    public void ParseIssues_SingleMisalignmentIssue_CreatesIssue()
    {
        var json = "{\"issues\": [{\"type\": \"misalignment\", \"severity\": \"info\", \"detail\": \"Buttons not aligned\"}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("VIS007", result[0].RuleId);
        Assert.AreEqual(Severity.Info, result[0].Severity);
        Assert.AreEqual("Buttons not aligned", result[0].Detail);
    }

    [TestMethod]
    public void ParseIssues_SingleColorContrastIssue_CreatesIssue()
    {
        var json = "{\"issues\": [{\"type\": \"color_contrast\", \"severity\": \"error\"}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("VIS007", result[0].RuleId);
        Assert.AreEqual(Severity.Error, result[0].Severity);
    }

    [TestMethod]
    public void ParseIssues_SingleAccessibilityIssue_CreatesIssue()
    {
        var json = "{\"issues\": [{\"type\": \"accessibility\", \"severity\": \"warning\", \"detail\": \"Missing alt text\"}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("VIS007", result[0].RuleId);
        Assert.AreEqual(Severity.Warning, result[0].Severity);
    }

    [TestMethod]
    public void ParseIssues_UnknownType_DefaultsToVis007()
    {
        var json = "{\"issues\": [{\"type\": \"unknown_type\", \"severity\": \"error\"}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("VIS007", result[0].RuleId);
    }

    [TestMethod]
    public void ParseIssues_UnknownSeverity_DefaultsToWarning()
    {
        var json = "{\"issues\": [{\"type\": \"overlap\", \"severity\": \"critical\"}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual(Severity.Warning, result[0].Severity);
    }

    [TestMethod]
    public void ParseIssues_MultipleIssues_ParsesAll()
    {
        var json = @"{
            ""issues"": [
                {""type"": ""overlap"", ""severity"": ""error"", ""detail"": ""First issue""},
                {""type"": ""misalignment"", ""severity"": ""info""},
                {""type"": ""clipping"", ""severity"": ""warning""}
            ]
        }";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(3, result.Count);
        Assert.AreEqual("overlap", result[0].Metadata["type"]);
        Assert.AreEqual(Severity.Error, result[0].Severity);
        Assert.AreEqual("misalignment", result[1].Metadata["type"]);
        Assert.AreEqual(Severity.Info, result[1].Severity);
        Assert.AreEqual("clipping", result[2].Metadata["type"]);
        Assert.AreEqual(Severity.Warning, result[2].Severity);
    }

    [TestMethod]
    public void ParseIssues_WithControls_FillsControlInfo()
    {
        var json = "{\"issues\": [{\"type\": \"overlap\", \"severity\": \"error\", \"controls\": [\"btn1\", \"btn2\"]}]}";
        var controls = new List<ControlRect>
        {
            new ControlRect("btn1", "Button", new Rectangle(0, 0, 100, 50), new Point(0, 0), new Size(100, 50),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };
        var image = TestImageHelper.WhiteCanvas(200, 100);
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = new HeuristicConfig() };
        var ctx = new VisualContext(
            ScreenshotImage.FromBytes(image), controls,
            new Size(200, 100), 96f, 96f, image, visualConfig);

        var result = VisionQaJsonParser.ParseIssues(json, ctx);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual("btn1", result[0].ControlName);
        Assert.AreEqual("Button", result[0].ControlType);
        CollectionAssert.AreEqual(new[] { "btn1", "btn2" }, result[0].Metadata["controls"] as string[]);
    }

    [TestMethod]
    public void ParseIssues_WithNullContext_SkipsControlLookup()
    {
        var json = "{\"issues\": [{\"type\": \"overlap\", \"severity\": \"error\", \"controls\": [\"btn1\"]}]}";
        var result = VisionQaJsonParser.ParseIssues(json, null);

        Assert.AreEqual(1, result.Count);
        Assert.IsNull(result[0].ControlName);
        Assert.IsNull(result[0].ControlType);
    }

    [TestMethod]
    public void ParseIssues_MalformedJson_CatchesException_ReturnsEmpty()
    {
        var json = "{\"issues\": [invalid json]}";
        var result = VisionQaJsonParser.ParseIssues(json);
        CollectionAssert.AreEqual(Array.Empty<VisualIssue>(), result);
    }

    [TestMethod]
    public void ParseIssues_IssuesIsString_ReturnsEmpty()
    {
        var json = "{\"issues\": \"not an array\"}";
        var result = VisionQaJsonParser.ParseIssues(json);
        CollectionAssert.AreEqual(Array.Empty<VisualIssue>(), result);
    }

    [TestMethod]
    public void ParseIssues_DefaultDetail_UsesFallback()
    {
        var json = "{\"issues\": [{\"type\": \"overlap\", \"severity\": \"warning\", \"controls\": [\"btn1\"]}]}";
        var controls = new List<ControlRect>
        {
            new ControlRect("btn1", "Button", new Rectangle(0, 0, 100, 50), new Point(0, 0), new Size(100, 50),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };
        var image = TestImageHelper.WhiteCanvas(200, 100);
        var visualConfig = new VisualAnalysisConfig { Enabled = true, Heuristic = new HeuristicConfig() };
        var ctx = new VisualContext(
            ScreenshotImage.FromBytes(image), controls,
            new Size(200, 100), 96f, 96f, image, visualConfig);

        var result = VisionQaJsonParser.ParseIssues(json, ctx);

        Assert.IsTrue(result[0].Detail.Contains("overlap"));
        Assert.IsTrue(result[0].Detail.Contains("btn1"));
    }

    [TestMethod]
    public void ParseIssues_EmptyControlsArray_UsesFallbackDetail()
    {
        var json = "{\"issues\": [{\"type\": \"overlap\", \"severity\": \"error\", \"controls\": []}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        Assert.IsTrue(result[0].Detail.Contains("overlap"));
    }

    [TestMethod]
    public void ParseIssues_SeverityCaseInsensitive()
    {
        var json = "{\"issues\": [{\"type\": \"overlap\", \"severity\": \"ERROR\"}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        Assert.AreEqual(Severity.Error, result[0].Severity);
    }

    [TestMethod]
    public void ParseIssues_WithFixSuggestion_IncludesSuggestion()
    {
        var json = "{\"issues\": [{\"type\": \"overlap\", \"severity\": \"error\"}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        Assert.IsTrue(!string.IsNullOrEmpty(result[0].FixSuggestion));
        Assert.IsTrue(result[0].FixSuggestion!.Contains("vision"));
    }

    [TestMethod]
    public void ParseIssues_VisionRuleName_TitleCased()
    {
        var json = "{\"issues\": [{\"type\": \"misalignment\", \"severity\": \"warning\"}]}";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(1, result.Count);
        Assert.IsTrue(result[0].RuleName.Contains("Misalignment"));
    }

    [TestMethod]
    public void ParseIssues_MultipleIssues_WithDifferentSeverities()
    {
        var json = @"{
            ""issues"": [
                {""type"": ""overlap"", ""severity"": ""error""},
                {""type"": ""color_contrast"", ""severity"": ""warning""},
                {""type"": ""accessibility"", ""severity"": ""info""}
            ]
        }";
        var result = VisionQaJsonParser.ParseIssues(json);

        Assert.AreEqual(3, result.Count);
        Assert.AreEqual(Severity.Error, result[0].Severity);
        Assert.AreEqual(Severity.Warning, result[1].Severity);
        Assert.AreEqual(Severity.Info, result[2].Severity);
    }
}
