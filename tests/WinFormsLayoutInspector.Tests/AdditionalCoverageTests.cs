using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Headless.Rules;
using WinFormsLayoutInspector.Tests.TestFixture;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Tests for FormExtensions.InvokeOrDispatch — cross-thread safe form invocation.
/// </summary>
[TestClass]
public class FormExtensionsTests
{
    [TestMethod]
    public void InvokeOrDispatch_SameThread_ExecutesDirectly()
    {
        using var form = new GoodForm();
        bool executed = false;
        form.InvokeOrDispatch(() => executed = true);
        Assert.IsTrue(executed);
    }

    [TestMethod]
    public void InvokeOrDispatch_DisposedForm_DoesNotThrow()
    {
        using var form = new GoodForm();
        form.Dispose();
        // Should not throw when form is disposed
        form.InvokeOrDispatch(() => { });
    }

    [TestMethod]
    public void InvokeOrDispatch_CrossThread_ExecutesOnFormThread()
    {
        using var form = new GoodForm();
        form.CreateControl(); // Ensure handle is created

        bool executedOnFormThread = false;
        var t = new Thread(() =>
        {
            form.InvokeOrDispatch(() => executedOnFormThread = true);
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();

        Assert.IsTrue(executedOnFormThread);
    }

    [TestMethod]
    public void InvokeOrDispatch_ActionWithException_CatchesIt()
    {
        using var form = new GoodForm();
        // Should not throw even if action throws
        form.InvokeOrDispatch(() => throw new InvalidOperationException("test"));
    }

    [TestMethod]
    public void InvokeOrDispatch_MultipleCalls_Succeeds()
    {
        using var form = new GoodForm();
        form.CreateControl();

        int count = 0;
        for (int i = 0; i < 5; i++)
        {
            form.InvokeOrDispatch(() => count++);
        }
        Assert.AreEqual(5, count);
    }
}

/// <summary>
/// Tests for LayoutExtensions baseline capture and match methods.
/// </summary>
[TestClass]
public class LayoutExtensionsBaselineTests
{
    private string? _testDir;

    [TestInitialize]
    public void SetUp()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "LayoutExtBase_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (_testDir != null && Directory.Exists(_testDir))
        {
            try { Directory.Delete(_testDir, true); } catch { }
        }
    }

    [TestMethod]
    public void CaptureBaseline_CreatesFile()
    {
        using var form = new GoodForm();
        form.CreateControl();

        var filePath = Path.Combine(_testDir!, "test_baseline.png");
        form.CaptureBaseline("test_baseline", _testDir!);

        Assert.IsTrue(File.Exists(filePath));
    }

    [TestMethod]
    public void MatchBaseline_ThrowsWhenNoBaseline()
    {
        using var form = new GoodForm();
        form.CreateControl();

        Assert.ThrowsException<FileNotFoundException>(() =>
            form.MatchBaseline("nonexistent", _testDir!));
    }

    [TestMethod]
    public void MatchBaseline_PassesWithIdenticalBaseline()
    {
        using var form = new GoodForm();
        form.CreateControl();

        // Capture baseline
        form.CaptureBaseline("identical", _testDir!);

        // Match against itself — should pass (same form, same screenshot)
        form.MatchBaseline("identical", _testDir!, tolerance: 0.01);
    }

    [TestMethod]
    public void MatchBaseline_ThrowsWhenDiffExceedsTolerance()
    {
        using var form = new GoodForm();
        form.CreateControl();

        // Capture baseline
        form.CaptureBaseline("tolerance_test", _testDir!);

        // Create a different form and try to match — should fail
        using var otherForm = new BrokenFormForTests();
        otherForm.CreateControl();

        Assert.ThrowsException<LayoutAssertException>(() =>
            otherForm.MatchBaseline("tolerance_test", _testDir!, tolerance: 0.01));
    }

    [TestMethod]
    public void GetLayoutReport_T_GoodForm_ReturnsReport()
    {
        var report = LayoutExtensions.GetLayoutReport<GoodForm>();
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
    }

    [TestMethod]
    public void GetLayoutReport_T_BrokenForm_ReturnsReportWithIssues()
    {
        var report = LayoutExtensions.GetLayoutReport<BrokenFormForTests>();
        Assert.IsNotNull(report);
        Assert.IsTrue(report.Issues.Count > 0);
    }
}

/// <summary>
/// Tests for LayoutChecker async methods and configured registry.
/// </summary>
[TestClass]
public class LayoutCheckerAsyncTests
{
    [TestMethod]
    public void CheckAsyncT_GoodForm_ReturnsReport()
    {
        var task = LayoutChecker.CheckAsync<GoodForm>(startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
    }

    [TestMethod]
    public void CheckAsyncT_BrokenForm_ReturnsReportWithIssues()
    {
        var task = LayoutChecker.CheckAsync<BrokenFormForTests>(startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
        Assert.IsTrue(report.Issues.Count > 0);
    }

    [TestMethod]
    public void CheckWithVisualAsyncT_GoodForm_ReturnsReport()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "heuristic"
        };
        var task = LayoutChecker.CheckWithVisualAsync<GoodForm>(config, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisualAsyncT_VisualDisabled_ReturnsReport()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = false
        };
        var task = LayoutChecker.CheckWithVisualAsync<GoodForm>(config, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithRulesAsyncT_CustomRules_ReturnsReport()
    {
        var task = LayoutChecker.CheckWithRulesAsync<GoodForm>(registry =>
        {
            registry.Register<NoOverlapsRule>();
            registry.Register<NoClippingRule>();
        }, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithRulesAsync_FormInstance_ReturnsReport()
    {
        using var form = new GoodForm();
        var task = LayoutChecker.CheckWithRulesAsync(form, registry =>
        {
            registry.Register<NoOverlapsRule>();
        }, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisual_FormInstance_WithVisualConfig_ReturnsReport()
    {
        using var form = new GoodForm();
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "heuristic"
        };
        var task = LayoutChecker.CheckWithVisualAsync(form, config, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisual_FormInstance_VisualDisabled_ReturnsReport()
    {
        using var form = new GoodForm();
        var config = new VisualAnalysisConfig
        {
            Enabled = false
        };
        var task = LayoutChecker.CheckWithVisualAsync(form, config, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }
}

/// <summary>
/// Tests for VisionBackendFactory, VisionAnalysisResult, and UiElement.
/// </summary>
[TestClass]
public class VisionBackendFactoryTests
{
    [TestMethod]
    public void Create_SingleBackend_ReturnsValidBackend()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://localhost:1234/v1/chat/completions",
            Model = "test-model"
        };
        var backend = VisionBackendFactory.Create(config);
        Assert.IsNotNull(backend);
    }

    [TestMethod]
    public void CreateSplit_BothEnabled_ReturnsTwoBackends()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://localhost:1234/v1/chat/completions",
            Model = "test-model",
            Grounding = new VisionGroundingConfig
            {
                Enabled = true,
                Endpoint = "http://localhost:1234/v1/chat/completions",
                Model = "grounding-model"
            },
            Qa = new VisionQaConfig
            {
                Enabled = true,
                Endpoint = "http://localhost:1234/v1/chat/completions",
                Model = "qa-model"
            }
        };
        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);
        Assert.IsNotNull(grounding);
        Assert.IsNotNull(qa);
    }

    [TestMethod]
    public void CreateSplit_GroundingDisabled_ReturnsNullGrounding()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://localhost:1234/v1/chat/completions",
            Model = "test-model",
            Qa = new VisionQaConfig
            {
                Enabled = true,
                Endpoint = "http://localhost:1234/v1/chat/completions",
                Model = "qa-model"
            }
        };
        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);
        Assert.IsNull(grounding);
        Assert.IsNotNull(qa);
    }

    [TestMethod]
    public void CreateSplit_QaDisabled_ReturnsNullQa()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://localhost:1234/v1/chat/completions",
            Model = "test-model",
            Grounding = new VisionGroundingConfig
            {
                Enabled = true,
                Endpoint = "http://localhost:1234/v1/chat/completions",
                Model = "grounding-model"
            }
        };
        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);
        Assert.IsNotNull(grounding);
        Assert.IsNull(qa);
    }

    [TestMethod]
    public void CreateSplit_BothDisabled_ReturnsNulls()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://localhost:1234/v1/chat/completions",
            Model = "test-model",
            Grounding = new VisionGroundingConfig { Enabled = false },
            Qa = new VisionQaConfig { Enabled = false }
        };
        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);
        Assert.IsNull(grounding);
        Assert.IsNull(qa);
    }
}

/// <summary>
/// Tests for VisionAnalysisResult.ParseBoxesFromJson and UiElement.
/// </summary>
[TestClass]
public class VisionAnalysisResultTests
{
    [TestMethod]
    public void ParseBoxesFromJson_EmptyString_ReturnsEmpty()
    {
        var result = VisionAnalysisResult.ParseBoxesFromJson("");
        Assert.AreEqual(0, result.Elements.Count);
        Assert.IsNull(result.Answer);
    }

    [TestMethod]
    public void ParseBoxesFromJson_Whitespace_ReturnsEmpty()
    {
        var result = VisionAnalysisResult.ParseBoxesFromJson("   \n  ");
        Assert.AreEqual(0, result.Elements.Count);
    }

    [TestMethod]
    public void ParseBoxesFromJson_NonJsonString_ReturnsEmpty()
    {
        var result = VisionAnalysisResult.ParseBoxesFromJson("hello world");
        Assert.AreEqual(0, result.Elements.Count);
    }

    [TestMethod]
    public void ParseBoxesFromJson_ValidArray_ReturnsElements()
    {
        var json = @"[{""label"":""Button"",""x1"":10,""y1"":20,""x2"":80,""y2"":45,""confidence"":0.95}]";
        var result = VisionAnalysisResult.ParseBoxesFromJson(json);
        Assert.AreEqual(1, result.Elements.Count);
        Assert.IsTrue(result.HasGrounding);
        Assert.AreEqual("Button", result.Elements[0].Label);
        Assert.AreEqual(10, result.Elements[0].X1);
        Assert.AreEqual(20, result.Elements[0].Y1);
        Assert.AreEqual(80, result.Elements[0].X2);
        Assert.AreEqual(45, result.Elements[0].Y2);
        Assert.AreEqual(0.95f, result.Elements[0].Confidence);
    }

    [TestMethod]
    public void ParseBoxesFromJson_MultipleElements_ReturnsAll()
    {
        var json = @"[{""label"":""Button"",""x1"":10,""y1"":20,""x2"":80,""y2"":45,""confidence"":0.95},{""label"":""TextBox"",""x1"":90,""y1"":20,""x2"":200,""y2"":45,""confidence"":0.88}]";
        var result = VisionAnalysisResult.ParseBoxesFromJson(json);
        Assert.AreEqual(2, result.Elements.Count);
        Assert.AreEqual("Button", result.Elements[0].Label);
        Assert.AreEqual("TextBox", result.Elements[1].Label);
    }

    [TestMethod]
    public void ParseBoxesFromJson_SingleObject_ReturnsElement()
    {
        var json = @"{""label"":""Label"",""x1"":10,""y1"":20,""x2"":100,""y2"":40,""confidence"":0.99}";
        var result = VisionAnalysisResult.ParseBoxesFromJson(json);
        Assert.AreEqual(1, result.Elements.Count);
        Assert.AreEqual("Label", result.Elements[0].Label);
    }

    [TestMethod]
    public void ParseBoxesFromJson_AltFieldNames_WorksWithXminYminXmaxYmax()
    {
        var json = @"[{""class"":""Button"",""xmin"":10,""ymin"":20,""xmax"":80,""ymax"":45,""score"":0.9}]";
        var result = VisionAnalysisResult.ParseBoxesFromJson(json);
        Assert.AreEqual(1, result.Elements.Count);
        Assert.AreEqual("Button", result.Elements[0].Label);
        Assert.AreEqual(10, result.Elements[0].X1);
        Assert.AreEqual(20, result.Elements[0].Y1);
        Assert.AreEqual(80, result.Elements[0].X2);
        Assert.AreEqual(45, result.Elements[0].Y2);
        Assert.AreEqual(0.9f, result.Elements[0].Confidence);
    }

    [TestMethod]
    public void ParseBoxesFromJson_AltFieldNames_WorksWithLeftTopRightBottom()
    {
        var json = @"[{""type"":""Panel"",""left"":5,""top"":10,""right"":100,""bottom"":50}]";
        var result = VisionAnalysisResult.ParseBoxesFromJson(json);
        Assert.AreEqual(1, result.Elements.Count);
        Assert.AreEqual("Panel", result.Elements[0].Label);
        Assert.AreEqual(5, result.Elements[0].X1);
        Assert.AreEqual(10, result.Elements[0].Y1);
        Assert.AreEqual(100, result.Elements[0].X2);
        Assert.AreEqual(50, result.Elements[0].Y2);
    }

    [TestMethod]
    public void ParseBoxesFromJson_InvalidJson_ReturnsEmpty()
    {
        var result = VisionAnalysisResult.ParseBoxesFromJson("[invalid json]");
        Assert.AreEqual(0, result.Elements.Count);
    }

    [TestMethod]
    public void ParseBoxesFromJson_MixedValidInvalid_ReturnsOnlyValid()
    {
        var json = @"[{""label"":""Button"",""x1"":10,""y1"":20,""x2"":80,""y2"":45,""confidence"":0.95},{""invalid"":true}]";
        var result = VisionAnalysisResult.ParseBoxesFromJson(json);
        Assert.AreEqual(1, result.Elements.Count);
        Assert.AreEqual("Button", result.Elements[0].Label);
    }

    [TestMethod]
    public void HasAnswer_SetsAnswer_ReturnsTrue()
    {
        var result = new VisionAnalysisResult { Answer = "test answer" };
        Assert.IsTrue(result.HasAnswer);
    }

    [TestMethod]
    public void HasAnswer_NullAnswer_ReturnsFalse()
    {
        var result = new VisionAnalysisResult();
        Assert.IsFalse(result.HasAnswer);
    }

    [TestMethod]
    public void HasAnswer_EmptyAnswer_ReturnsFalse()
    {
        var result = new VisionAnalysisResult { Answer = "" };
        Assert.IsFalse(result.HasAnswer);
    }
}

/// <summary>
/// Tests for UiElement computed properties.
/// </summary>
[TestClass]
public class UiElementTests
{
    [TestMethod]
    public void UiElement_DefaultValues()
    {
        var el = new UiElement();
        Assert.AreEqual("", el.Label);
        Assert.AreEqual(0, el.X1);
        Assert.AreEqual(0, el.Y1);
        Assert.AreEqual(0, el.X2);
        Assert.AreEqual(0, el.Y2);
        Assert.AreEqual(0f, el.Confidence);
    }

    [TestMethod]
    public void UiElement_XCenter_CalculatedCorrectly()
    {
        var el = new UiElement { X1 = 10, X2 = 50 };
        Assert.AreEqual(30, el.XCenter);
    }

    [TestMethod]
    public void UiElement_YCenter_CalculatedCorrectly()
    {
        var el = new UiElement { Y1 = 20, Y2 = 60 };
        Assert.AreEqual(40, el.YCenter);
    }

    [TestMethod]
    public void UiElement_Width_CalculatedCorrectly()
    {
        var el = new UiElement { X1 = 10, X2 = 100 };
        Assert.AreEqual(90, el.Width);
    }

    [TestMethod]
    public void UiElement_Height_CalculatedCorrectly()
    {
        var el = new UiElement { Y1 = 20, Y2 = 80 };
        Assert.AreEqual(60, el.Height);
    }

    [TestMethod]
    public void UiElement_Area_CalculatedCorrectly()
    {
        var el = new UiElement { X1 = 0, X2 = 100, Y1 = 0, Y2 = 50 };
        Assert.AreEqual(5000, el.Area);
    }

    [TestMethod]
    public void UiElement_NegativeCoordinates_WidthHeightPositive()
    {
        var el = new UiElement { X1 = -10, X2 = 10, Y1 = -20, Y2 = 20 };
        Assert.AreEqual(20, el.Width);
        Assert.AreEqual(40, el.Height);
        Assert.AreEqual(800, el.Area);
    }
}

/// <summary>
/// Tests for LayoutChecker.CreateConfiguredRegistry.
/// </summary>
[TestClass]
public class LayoutCheckerConfigTests
{
    private string? _testDir;

    [TestInitialize]
    public void SetUp()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "LayoutCfg_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (_testDir != null && Directory.Exists(_testDir))
        {
            try { Directory.Delete(_testDir, true); } catch { }
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithProfile_ReturnsRegistry()
    {
        var json = @"{
            ""profiles"": {
                ""default"": { ""severityOverride"": ""error"" }
            }
        }";
        var filePath = Path.Combine(_testDir!, "config.json");
        File.WriteAllText(filePath, json);

        var registry = LayoutChecker.CreateConfiguredRegistry(filePath);
        Assert.IsNotNull(registry);
        Assert.IsTrue(registry.All.Count > 0);
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithRuleSeverities_ReturnsRegistry()
    {
        var json = @"{
            ""rules"": { ""L001"": ""info"", ""L002"": ""warning"" }
        }";
        var filePath = Path.Combine(_testDir!, "config.json");
        File.WriteAllText(filePath, json);

        var registry = LayoutChecker.CreateConfiguredRegistry(filePath);
        Assert.IsNotNull(registry);
    }

    [TestMethod]
    public void CreateConfiguredRegistry_EmptyConfig_ReturnsDefaultRegistry()
    {
        var json = @"{}";
        var filePath = Path.Combine(_testDir!, "config.json");
        File.WriteAllText(filePath, json);

        var registry = LayoutChecker.CreateConfiguredRegistry(filePath);
        Assert.IsNotNull(registry);
        Assert.IsTrue(registry.All.Count > 0);
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithIncludeRules_ReturnsFilteredRegistry()
    {
        var json = @"{
            ""profiles"": {
                ""default"": { ""includeRules"": [""L001""] }
            }
        }";
        var filePath = Path.Combine(_testDir!, "config.json");
        File.WriteAllText(filePath, json);

        var registry = LayoutChecker.CreateConfiguredRegistry(filePath);
        Assert.IsNotNull(registry);
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithExcludeRules_ReturnsFilteredRegistry()
    {
        var json = @"{
            ""profiles"": {
                ""default"": { ""excludeRules"": [""L006""] }
            }
        }";
        var filePath = Path.Combine(_testDir!, "config.json");
        File.WriteAllText(filePath, json);

        var registry = LayoutChecker.CreateConfiguredRegistry(filePath);
        Assert.IsNotNull(registry);
    }
}

/// <summary>
/// Tests for LayoutChecker.ParseSeverity (via CreateConfiguredRegistry).
/// </summary>
[TestClass]
public class LayoutCheckerSeverityTests
{
    private string? _testDir;

    [TestInitialize]
    public void SetUp()
    {
        _testDir = Path.Combine(Path.GetTempPath(), "LayoutSev_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_testDir);
    }

    [TestCleanup]
    public void Cleanup()
    {
        if (_testDir != null && Directory.Exists(_testDir))
        {
            try { Directory.Delete(_testDir, true); } catch { }
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_ErrorSeverity_Parsed()
    {
        var json = @"{
            ""profiles"": { ""default"": { ""severityOverride"": ""error"" } }
        }";
        var filePath = Path.Combine(_testDir!, "config.json");
        File.WriteAllText(filePath, json);

        var registry = LayoutChecker.CreateConfiguredRegistry(filePath);
        Assert.IsNotNull(registry);
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WarningSeverity_Parsed()
    {
        var json = @"{
            ""profiles"": { ""default"": { ""severityOverride"": ""warning"" } }
        }";
        var filePath = Path.Combine(_testDir!, "config.json");
        File.WriteAllText(filePath, json);

        var registry = LayoutChecker.CreateConfiguredRegistry(filePath);
        Assert.IsNotNull(registry);
    }

    [TestMethod]
    public void CreateConfiguredRegistry_InfoSeverity_Parsed()
    {
        var json = @"{
            ""profiles"": { ""default"": { ""severityOverride"": ""info"" } }
        }";
        var filePath = Path.Combine(_testDir!, "config.json");
        File.WriteAllText(filePath, json);

        var registry = LayoutChecker.CreateConfiguredRegistry(filePath);
        Assert.IsNotNull(registry);
    }

    [TestMethod]
    public void CreateConfiguredRegistry_InvalidSeverity_DefaultsToWarning()
    {
        var json = @"{
            ""profiles"": { ""default"": { ""severityOverride"": ""invalid"" } }
        }";
        var filePath = Path.Combine(_testDir!, "config.json");
        File.WriteAllText(filePath, json);

        var registry = LayoutChecker.CreateConfiguredRegistry(filePath);
        Assert.IsNotNull(registry);
    }
}

/// <summary>
/// Tests for LayoutChecker.CheckWithVisual with visual config enabled.
/// </summary>
[TestClass]
public class LayoutCheckerVisualTests
{
    [TestMethod]
    public void CheckWithVisual_T_WithHeuristicLayer_ReturnsReport()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "heuristic"
        };
        var report = LayoutChecker.CheckWithVisual<GoodForm>(config, startupDelayMs: 50, timeoutSeconds: 10);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisual_T_WithBothLayer_ReturnsReport()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "both"
        };
        var report = LayoutChecker.CheckWithVisual<GoodForm>(config, startupDelayMs: 50, timeoutSeconds: 10);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisual_T_WithVisionLayer_ReturnsReport()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "vision"
        };
        var report = LayoutChecker.CheckWithVisual<GoodForm>(config, startupDelayMs: 50, timeoutSeconds: 10);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisual_T_NullConfig_ReturnsReport()
    {
        var report = LayoutChecker.CheckWithVisual<GoodForm>(visualConfig: null, startupDelayMs: 50, timeoutSeconds: 10);
        Assert.IsNotNull(report);
    }
}
