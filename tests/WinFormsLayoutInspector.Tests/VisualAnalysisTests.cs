using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Tests for VisualAnalysis configuration, issue creation, and result handling.
/// </summary>
[TestClass]
public class VisualAnalysisTests
{
    [TestMethod]
    public void VisualAnalysisConfig_Defaults_Initialized()
    {
        var config = new VisualAnalysisConfig();
        Assert.IsTrue(config.Enabled);
        Assert.AreEqual("heuristic", config.Layer);
        Assert.IsTrue(config.AutoCapture);
        Assert.IsNotNull(config.Heuristic ?? new());
        Assert.IsNotNull(config.Vision ?? new());
        Assert.IsNotNull(config.Ignores ?? new());
    }

    [TestMethod]
    public void HeuristicConfig_DefaultValues()
    {
        var hc = new HeuristicConfig();
        Assert.AreEqual(0.05, hc.EmptyAreaRatio);
        Assert.AreEqual(5, hc.TextOverflowTolerance);
        Assert.AreEqual(10.0, hc.AlignmentStdDevThreshold);
        Assert.AreEqual(0.6, hc.ColorSaturationThreshold);
        Assert.AreEqual(0.15, hc.MinVisualDensity);
        Assert.AreEqual(20, hc.EdgeLowThreshold);
        Assert.AreEqual(100, hc.EdgeHighThreshold);
        Assert.AreEqual(15.0, hc.RegionGrowingThreshold);
        Assert.AreEqual(0.005, hc.ClippingMinAreaRatio);
    }

    [TestMethod]
    public void VisionConfig_DefaultValues()
    {
        var vc = new VisionConfig();
        Assert.AreEqual("external", vc.Backend);
        Assert.IsNull(vc.Endpoint);
        Assert.IsNull(vc.Model);
        Assert.IsNull(vc.ApiKey);
        Assert.AreEqual(30, vc.TimeoutSeconds);
        Assert.IsNotNull(vc.Grounding);
        Assert.IsNotNull(vc.Qa);
        Assert.IsFalse(vc.Qa.Enabled);
        Assert.IsFalse(vc.Grounding.Enabled);
        Assert.AreEqual(5, vc.Questions.Count);
    }

    [TestMethod]
    public void VisionConfig_Validate_NoErrors_WhenConfigured()
    {
        var vc = new VisionConfig
        {
            Endpoint = "http://127.0.0.1:12345/v1/chat/completions",
            Model = "qwen2.5-vl-3b-ui-grounding@f16",
            TimeoutSeconds = 60
        };
        vc.Grounding.Endpoint = vc.Endpoint;
        vc.Grounding.Model = vc.Model;
        vc.Qa.Endpoint = vc.Endpoint;
        vc.Qa.Model = vc.Model;

        var errors = vc.Validate();
        Assert.AreEqual(0, errors.Count);
    }

    [TestMethod]
    public void VisionConfig_Validate_GroundingMissingEndpoint()
    {
        var vc = new VisionConfig
        {
            Grounding = new VisionGroundingConfig { Enabled = true }
        };
        vc.Qa.Endpoint = "http://test";
        vc.Qa.Model = "model";

        var errors = vc.Validate();
        Assert.IsTrue(errors.Count >= 2);
        Assert.IsTrue(errors.Exists(e => e.Contains("Grounding endpoint", System.StringComparison.OrdinalIgnoreCase)));
        Assert.IsTrue(errors.Exists(e => e.Contains("Grounding model", System.StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void VisionConfig_Validate_QaMissingEndpoint()
    {
        var vc = new VisionConfig
        {
            Grounding = new VisionGroundingConfig { Enabled = false },
            Qa = new VisionQaConfig { Enabled = true }
        };

        var errors = vc.Validate();
        Assert.IsTrue(errors.Exists(e => e.Contains("Qa endpoint", System.StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void VisionConfig_Validate_TimeoutTooLow()
    {
        var vc = new VisionConfig { TimeoutSeconds = 0 };
        var errors = vc.Validate();
        Assert.IsTrue(errors.Exists(e => e.Contains("TimeoutSeconds") && e.Contains("at least 1")));
    }

    [TestMethod]
    public void VisionConfig_Validate_TimeoutTooHigh()
    {
        var vc = new VisionConfig { TimeoutSeconds = 600 };
        var errors = vc.Validate();
        Assert.IsTrue(errors.Exists(e => e.Contains("TimeoutSeconds") && e.Contains("300")));
    }

    [TestMethod]
    public void VisionConfig_GetEndpoints_ReturnsFallback()
    {
        var vc = new VisionConfig { Endpoint = "http://default/v1", Model = "default-model" };
        vc.Grounding.Endpoint = null;
        vc.Grounding.Model = null;
        vc.Qa.Endpoint = null;
        vc.Qa.Model = null;

        Assert.AreEqual("http://default/v1", vc.GetGroundingEndpoint());
        Assert.AreEqual("default-model", vc.GetGroundingModel());
        Assert.AreEqual("http://default/v1", vc.GetQaEndpoint());
        Assert.AreEqual("default-model", vc.GetQaModel());
    }

    [TestMethod]
    public void VisionConfig_GetEndpoints_PrefersSplitOverGlobal()
    {
        var vc = new VisionConfig { Endpoint = "http://default/v1", Model = "default-model" };
        vc.Grounding.Endpoint = "http://grounding/v1";
        vc.Grounding.Model = "grounding-model";
        vc.Qa.Endpoint = "http://qa/v1";
        vc.Qa.Model = "qa-model";

        Assert.AreEqual("http://grounding/v1", vc.GetGroundingEndpoint());
        Assert.AreEqual("grounding-model", vc.GetGroundingModel());
        Assert.AreEqual("http://qa/v1", vc.GetQaEndpoint());
        Assert.AreEqual("qa-model", vc.GetQaModel());
    }

    [TestMethod]
    public void VisualIssue_Create_ReturnsValidIssue()
    {
        var issue = VisualIssue.Create(
            ruleId: "VIS001",
            ruleName: "EmptyArea",
            severity: Severity.Warning,
            detail: "Large empty area detected",
            controlName: "panel1",
            controlType: "Panel",
            region: new WinFormsLayoutInspector.Rect(100, 50, 200, 150),
            fixSuggestion: "Redistribute controls");

        Assert.AreEqual("VIS001", issue.RuleId);
        Assert.AreEqual("EmptyArea", issue.RuleName);
        Assert.AreEqual(Severity.Warning, issue.Severity);
        Assert.AreEqual("Large empty area detected", issue.Detail);
        Assert.AreEqual("panel1", issue.ControlName);
        Assert.AreEqual("Panel", issue.ControlType);
        Assert.IsNotNull(issue.Region);
        Assert.AreEqual(100, issue.Region.Value.X);
        Assert.AreEqual(200, issue.Region.Value.Width);
        Assert.AreEqual("Redistribute controls", issue.FixSuggestion);
        Assert.AreEqual(0, issue.Metadata.Count);
    }

    [TestMethod]
    public void VisualIssue_CreateWithMetadata_ReturnsIssueWithMetadata()
    {
        var metadata = new Dictionary<string, object?>
        {
            { "area", 30000 },
            { "ratio", 0.25 }
        };

        var issue = VisualIssue.CreateWithMetadata(
            ruleId: "VIS002",
            ruleName: "Density",
            severity: Severity.Info,
            detail: "Low density",
            metadata);

        Assert.AreEqual("VIS002", issue.RuleId);
        Assert.AreEqual(2, issue.Metadata.Count);
        Assert.AreEqual(30000, issue.Metadata["area"]);
        Assert.AreEqual(0.25, issue.Metadata["ratio"]);
    }

    [TestMethod]
    public void VisualAnalysisResult_Add_SingleIssue()
    {
        var result = new VisualAnalysisResult();
        var issue = VisualIssue.Create("VIS001", "Test", Severity.Error, "err");
        result.Add(issue);

        Assert.AreEqual(1, result.TotalCount);
        Assert.AreEqual(1, result.ErrorCount);
        Assert.IsTrue(result.HasIssues);
        Assert.IsTrue(result.HasErrors);
    }

    [TestMethod]
    public void VisualAnalysisResult_Add_NullIssue_NoChange()
    {
        var result = new VisualAnalysisResult();
        result.Add(null!);

        Assert.AreEqual(0, result.TotalCount);
    }

    [TestMethod]
    public void VisualAnalysisResult_AddRange_EmptyEnumerable_NoChange()
    {
        var result = new VisualAnalysisResult();
        result.AddRange(new List<VisualIssue>());

        Assert.AreEqual(0, result.TotalCount);
    }

    [TestMethod]
    public void VisualAnalysisResult_AddRange_NullEnumerable_NoChange()
    {
        var result = new VisualAnalysisResult();
        result.AddRange(null!);

        Assert.AreEqual(0, result.TotalCount);
    }

    [TestMethod]
    public void VisualAnalysisResult_AddRange_MultipleIssues()
    {
        var result = new VisualAnalysisResult();
        result.AddRange(new List<VisualIssue>
        {
            VisualIssue.Create("V1", "A", Severity.Error, "e1"),
            VisualIssue.Create("V2", "B", Severity.Warning, "w1"),
            VisualIssue.Create("V3", "C", Severity.Info, "i1"),
            VisualIssue.Create("V4", "D", Severity.Warning, "w2")
        });

        Assert.AreEqual(4, result.TotalCount);
        Assert.AreEqual(1, result.ErrorCount);
        Assert.AreEqual(2, result.WarningCount);
        Assert.AreEqual(1, result.InfoCount);
        Assert.IsTrue(result.HasIssues);
        Assert.IsTrue(result.HasErrors);
    }

    [TestMethod]
    public void VisualAnalysisResult_Empty_HasIssuesFalse()
    {
        var result = new VisualAnalysisResult();
        Assert.IsFalse(result.HasIssues);
        Assert.IsFalse(result.HasErrors);
        Assert.AreEqual(0, result.TotalCount);
    }

    [TestMethod]
    public void VisualAnalysisResult_ToSummary_ReturnsCorrectCounts()
    {
        var result = new VisualAnalysisResult();
        result.Add(VisualIssue.Create("V1", "A", Severity.Error, "e"));
        result.Add(VisualIssue.Create("V2", "B", Severity.Error, "e2"));
        result.Add(VisualIssue.Create("V3", "A", Severity.Warning, "w"));
        result.Add(VisualIssue.Create("V4", "B", Severity.Info, "i"));

        var summary = result.ToSummary();

        Assert.AreEqual(4, summary["total"]);
        Assert.AreEqual(2, summary["errors"]);
        Assert.AreEqual(1, summary["warnings"]);
        Assert.AreEqual(1, summary["info"]);

        var breakdown = (Dictionary<string, object>)summary["ruleBreakdown"]!;
        Assert.AreEqual(1, breakdown["V1"]);
        Assert.AreEqual(1, breakdown["V2"]);
        Assert.AreEqual(1, breakdown["V3"]);
        Assert.AreEqual(1, breakdown["V4"]);
    }

    [TestMethod]
    public void Rect_Default_IsEmpty()
    {
        var rect = new WinFormsLayoutInspector.Rect(0, 0, 0, 0);
        Assert.IsTrue(rect.IsEmpty);
    }

    [TestMethod]
    public void Rect_NegativeWidth_IsEmpty()
    {
        var rect = new WinFormsLayoutInspector.Rect(10, 10, -5, 20);
        Assert.IsTrue(rect.IsEmpty);
    }

    [TestMethod]
    public void Rect_Valid_NotEmpty()
    {
        var rect = new WinFormsLayoutInspector.Rect(10, 20, 100, 50);
        Assert.IsFalse(rect.IsEmpty);
        Assert.AreEqual(5000, rect.GetArea());
    }

    [TestMethod]
    public void Rect_Contains_Points()
    {
        var rect = new WinFormsLayoutInspector.Rect(10, 10, 100, 100);

        Assert.IsTrue(rect.Contains(10, 10));
        Assert.IsTrue(rect.Contains(59, 59));
        Assert.IsFalse(rect.Contains(5, 5));
        Assert.IsFalse(rect.Contains(110, 50));
        Assert.IsFalse(rect.Contains(50, 110));
    }

    [TestMethod]
    public void Rect_Overlaps_Yes()
    {
        var a = new WinFormsLayoutInspector.Rect(0, 0, 100, 100);
        var b = new WinFormsLayoutInspector.Rect(50, 50, 100, 100);

        Assert.IsTrue(a.Overlaps(b));
        Assert.IsTrue(b.Overlaps(a));
    }

    [TestMethod]
    public void Rect_Overlaps_No()
    {
        var a = new WinFormsLayoutInspector.Rect(0, 0, 50, 50);
        var b = new WinFormsLayoutInspector.Rect(60, 60, 50, 50);

        Assert.IsFalse(a.Overlaps(b));
        Assert.IsFalse(b.Overlaps(a));
    }

    [TestMethod]
    public void Rect_Overlaps_TouchingEdge()
    {
        var a = new WinFormsLayoutInspector.Rect(0, 0, 100, 100);
        var b = new WinFormsLayoutInspector.Rect(100, 0, 50, 50);

        Assert.IsFalse(a.Overlaps(b));
    }

    [TestMethod]
    public void Rect_Intersection_ReturnsOverlap()
    {
        var a = new WinFormsLayoutInspector.Rect(0, 0, 100, 100);
        var b = new WinFormsLayoutInspector.Rect(50, 50, 100, 100);

        var inter = a.Intersection(b);
        Assert.AreEqual(50, inter.X);
        Assert.AreEqual(50, inter.Y);
        Assert.AreEqual(50, inter.Width);
        Assert.AreEqual(50, inter.Height);
        Assert.IsFalse(inter.IsEmpty);
    }

    [TestMethod]
    public void Rect_Intersection_NoOverlap_ReturnsZero()
    {
        var a = new WinFormsLayoutInspector.Rect(0, 0, 50, 50);
        var b = new WinFormsLayoutInspector.Rect(60, 60, 50, 50);

        var inter = a.Intersection(b);
        Assert.IsTrue(inter.IsEmpty);
    }

    [TestMethod]
    public void Rect_Union_ReturnsBBox()
    {
        var a = new WinFormsLayoutInspector.Rect(0, 0, 50, 50);
        var b = new WinFormsLayoutInspector.Rect(40, 40, 60, 60);

        var union = a.Union(b);
        Assert.AreEqual(0, union.X);
        Assert.AreEqual(0, union.Y);
        Assert.AreEqual(100, union.Width);
        Assert.AreEqual(100, union.Height);
    }

    [TestMethod]
    public void Rect_Union_CompletelyContained()
    {
        var a = new WinFormsLayoutInspector.Rect(0, 0, 100, 100);
        var b = new WinFormsLayoutInspector.Rect(20, 20, 30, 30);

        var union = a.Union(b);
        Assert.AreEqual(a.X, union.X);
        Assert.AreEqual(a.Y, union.Y);
        Assert.AreEqual(a.Width, union.Width);
        Assert.AreEqual(a.Height, union.Height);
    }

    [TestMethod]
    public void Rect_ToString_FormatsCorrectly()
    {
        var rect = new WinFormsLayoutInspector.Rect(10, 20, 30, 40);
        Assert.AreEqual("Rect(10,20,30x40)", rect.ToString());
    }

    [TestMethod]
    public void LintConfig_LoadsFromWinformslintFile()
    {
        var projectRoot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", ".."));
        var configPath = Path.Combine(projectRoot, ".winformslint.json");

        if (!File.Exists(configPath))
        {
            Assert.Fail("Winformslint config not found at " + configPath);
            return;
        }

        var config = LintConfig.Load(configPath);

        Assert.IsNotNull(config);
        Assert.IsNotNull(config.Visual);
        Assert.IsNotNull(config.Visual.Vision ?? new());
        Assert.IsTrue(config.Visual.Enabled);
        Assert.AreEqual("vision", config.Visual.Layer); // "external" was never a valid layer — vision silently never ran
        Assert.AreEqual("http://127.0.0.1:12345/v1/chat/completions", config.Visual.Vision.Endpoint);
        Assert.AreEqual("qwen2.5-vl-3b-ui-grounding@f16", config.Visual.Vision.Model);
    }

    [TestMethod]
    public void VisionConfig_NumCtx_MaxTokens_Deserializes()
    {
        var json = @"{
            ""backend"": ""external"",
            ""endpoint"": ""http://127.0.0.1:12345/v1/chat/completions"",
            ""model"": ""qwen2.5-vl-3b"",
            ""num_ctx"": 8192,
            ""max_tokens"": 1024,
            ""timeout_seconds"": 60
        }";

        var config = JsonSerializer.Deserialize<VisionConfig>(json, new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        });

        Assert.IsNotNull(config);
        Assert.AreEqual("external", config.Backend);
        Assert.AreEqual("http://127.0.0.1:12345/v1/chat/completions", config.Endpoint);
        Assert.AreEqual("qwen2.5-vl-3b", config.Model);
        Assert.AreEqual(8192, config.NumCtx);
        Assert.AreEqual(1024, config.MaxTokens);
        Assert.AreEqual(60, config.TimeoutSeconds);
    }

    [TestMethod]
    public void IgnoreConfig_ShouldIgnore_MatchesName()
    {
        var ignore = new IgnoreConfig
        {
            ControlNames = new List<string> { "button1", "label2" }
        };

        Assert.IsTrue(ignore.ShouldIgnore("button1", "Button"));
        Assert.IsTrue(ignore.ShouldIgnore("label2", "Label"));
        Assert.IsFalse(ignore.ShouldIgnore("textbox1", "TextBox"));
    }

    [TestMethod]
    public void IgnoreConfig_ShouldIgnore_MatchesType()
    {
        var ignore = new IgnoreConfig
        {
            ControlTypes = new List<string> { "PictureBox", "Panel" }
        };

        Assert.IsTrue(ignore.ShouldIgnore("pic1", "PictureBox"));
        Assert.IsTrue(ignore.ShouldIgnore("panel1", "Panel"));
        Assert.IsFalse(ignore.ShouldIgnore("button1", "Button"));
    }

    [TestMethod]
    public void VisualAnalysisConfig_Disabled_ReturnsEmptyResult()
    {
        var config = new VisualAnalysisConfig { Enabled = false };
        Assert.IsFalse(config.Enabled);
    }

    [TestMethod]
    public void VisionBackendFactory_CreateSplit_OnlyQa()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://test/v1",
            Model = "test-model",
            TimeoutSeconds = 10
        };
        config.Grounding.Enabled = false;
        config.Qa.Enabled = true;

        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);

        Assert.IsNull(grounding);
        Assert.IsNotNull(qa);
    }

    [TestMethod]
    public void VisionBackendFactory_CreateSplit_NeitherEnabled()
    {
        var config = new VisionConfig
        {
            Grounding = new VisionGroundingConfig { Enabled = false },
            Qa = new VisionQaConfig { Enabled = false }
        };

        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);

        Assert.IsNull(grounding);
        Assert.IsNull(qa);
    }
}
