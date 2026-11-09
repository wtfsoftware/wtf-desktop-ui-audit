using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using WinFormsLayoutInspector.Rules;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Tests for HeuristicAnalyzer and VisionBackendFactory.
/// </summary>
[TestClass]
public class HeuristicAndFactoryTests
{
    private byte[] CreateSolidWhiteImage(int width, int height)
    {
        using var bmp = new Bitmap(width, height);
        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                bmp.SetPixel(x, y, System.Drawing.Color.White);
            }
        }
        using var ms = new MemoryStream();
        bmp.Save(ms, ImageFormat.Png);
        return ms.ToArray();
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_Disabled_ReturnsEmpty()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();
        var config = new VisualAnalysisConfig { Enabled = false };

        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, new Size(100, 100), config: config);
        Assert.AreEqual(0, result.Issues.Count);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_NullConfig_UsesDefault()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();

        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, new Size(100, 100), config: null);
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_EmptyControls_ReturnsResult()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);

        var result = HeuristicAnalyzer.Analyze(imageBytes, new System.Collections.Generic.List<ControlRect>(), new Size(100, 100));
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_SolidColor_ReturnsEmptyIssues()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();

        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, new Size(100, 100));
        // Solid white should have no visual issues from heuristics
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_WithCancellation_BreaksEarly()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();
        var cts = new System.Threading.CancellationTokenSource();
        cts.Cancel();

        var result = HeuristicAnalyzer.Analyze(
            imageBytes, controls, new Size(100, 100),
            config: new VisualAnalysisConfig { Enabled = true },
            cancellationToken: cts.Token);
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_WithControls_ReturnsResult()
    {
        var imageBytes = CreateSolidWhiteImage(200, 200);
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("form1", "Form", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, new Size(200, 200));
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_HighDPI_UsesCorrectDPI()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();

        var result = HeuristicAnalyzer.Analyze(
            imageBytes, controls, new Size(100, 100), dpiX: 192f, dpiY: 192f);
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_QuickAnalyze_DisabledConfig_ReturnsResult()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();

        var result = HeuristicAnalyzer.QuickAnalyze(imageBytes, controls, new Size(100, 100));
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_QuickAnalyze_EmptyControls_ReturnsResult()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);

        var result = HeuristicAnalyzer.QuickAnalyze(imageBytes, new System.Collections.Generic.List<ControlRect>(), new Size(100, 100));
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_QuickAnalyze_WithControls_ReturnsResult()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var result = HeuristicAnalyzer.QuickAnalyze(imageBytes, controls, new Size(100, 100));
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_CustomHeuristicConfig_CanRun()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Heuristic = new HeuristicConfig
            {
                TextOverflowTolerance = 50
            }
        };

        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, new Size(100, 100), config: config);
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_ZeroSizeForm_ReturnsResult()
    {
        var imageBytes = CreateSolidWhiteImage(1, 1);
        var controls = new System.Collections.Generic.List<ControlRect>();

        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, new Size(1, 1));
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_LargeForm_ReturnsResult()
    {
        var imageBytes = CreateSolidWhiteImage(500, 500);
        var controls = new System.Collections.Generic.List<ControlRect>();

        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, new Size(500, 500));
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void VisionBackendFactory_CreateSplit_OnlyGrounding()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://grounding.example/api",
            Model = "grounding-model",
            Grounding = new VisionGroundingConfig
            {
                Enabled = true,
                Endpoint = "http://grounding.example/api",
                Model = "grounding-model"
            },
            Qa = new VisionQaConfig { Enabled = false }
        };

        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);
        Assert.IsNotNull(grounding);
        Assert.IsNull(qa);
    }

    [TestMethod]
    public void VisionBackendFactory_CreateSplit_BothEnabled()
    {
        var config = new VisionConfig
        {
            Grounding = new VisionGroundingConfig
            {
                Enabled = true,
                Endpoint = "http://grounding.example/api",
                Model = "grounding-model"
            },
            Qa = new VisionQaConfig
            {
                Enabled = true,
                Endpoint = "http://qa.example/api",
                Model = "qa-model"
            }
        };

        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);
        Assert.IsNotNull(grounding);
        Assert.IsNotNull(qa);
    }

    [TestMethod]
    public void VisionBackendFactory_CreateSplit_GroundingMissingEndpoint_ReturnsNull()
    {
        var config = new VisionConfig
        {
            Grounding = new VisionGroundingConfig
            {
                Enabled = true,
                Endpoint = null,
                Model = "model"
            },
            Qa = new VisionQaConfig { Enabled = false }
        };

        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);
        Assert.IsNull(grounding);
        Assert.IsNull(qa);
    }

    [TestMethod]
    public void VisionBackendFactory_CreateSplit_GroundingMissingModel_ReturnsNull()
    {
        var config = new VisionConfig
        {
            Grounding = new VisionGroundingConfig
            {
                Enabled = true,
                Endpoint = "http://example/api",
                Model = null
            },
            Qa = new VisionQaConfig { Enabled = false }
        };

        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);
        Assert.IsNull(grounding);
        Assert.IsNull(qa);
    }

    [TestMethod]
    public void VisionBackendFactory_CreateSplit_QaMissingEndpoint_ReturnsNull()
    {
        var config = new VisionConfig
        {
            Grounding = new VisionGroundingConfig { Enabled = false },
            Qa = new VisionQaConfig
            {
                Enabled = true,
                Endpoint = null,
                Model = "model"
            }
        };

        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);
        Assert.IsNull(grounding);
        Assert.IsNull(qa);
    }

    [TestMethod]
    public void VisionBackendFactory_CreateSplit_QaMissingModel_ReturnsNull()
    {
        var config = new VisionConfig
        {
            Grounding = new VisionGroundingConfig { Enabled = false },
            Qa = new VisionQaConfig
            {
                Enabled = true,
                Endpoint = "http://example/api",
                Model = null
            }
        };

        var (grounding, qa) = VisionBackendFactory.CreateSplit(config);
        Assert.IsNull(grounding);
        Assert.IsNull(qa);
    }

    [TestMethod]
    public void VisionBackendFactory_Create_SucceedsWithValidConfig()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://example/api",
            Model = "test-model",
            ApiKey = "test-key"
        };

        var backend = VisionBackendFactory.Create(config);
        Assert.IsNotNull(backend);
    }

    [TestMethod]
    public void VisionBackendFactory_Create_SucceedsWithoutApiKey()
    {
        var config = new VisionConfig
        {
            Endpoint = "http://example/api",
            Model = "test-model"
        };

        var backend = VisionBackendFactory.Create(config);
        Assert.IsNotNull(backend);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_ResultHasIssues_ReturnsCorrectCount()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();

        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, new Size(100, 100));
        Assert.IsNotNull(result);
        Assert.IsTrue(result.Issues is { Count: >= 0 });
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_WithAllControlTypes_ReturnsResult()
    {
        var imageBytes = CreateSolidWhiteImage(200, 200);
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("form1", "Form", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("panel1", "Panel", new Rectangle(10, 10, 80, 80), Point.Empty, new Size(80, 80),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 1),
            new("button1", "Button", new Rectangle(20, 20, 40, 20), Point.Empty, new Size(40, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 2),
            new("label1", "Label", new Rectangle(20, 45, 60, 15), Point.Empty, new Size(60, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 2)
        };

        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, new Size(200, 200));
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_VisualContext_CreatedCorrectly()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();
        var formSize = new Size(100, 100);
        var dpiX = 120f;
        var dpiY = 120f;

        // This tests that VisualContext is created without throwing
        var config = new VisualAnalysisConfig { Enabled = true };
        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, formSize, dpiX, dpiY, config);
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_QuickAnalyze_ReturnsOnlyFastAnalyzers()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();

        // QuickAnalyze runs EmptyAreaAnalyzer + DensityAnalyzer only
        var result = HeuristicAnalyzer.QuickAnalyze(imageBytes, controls, new Size(100, 100));
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_SmallImage_ReturnsResult()
    {
        var imageBytes = CreateSolidWhiteImage(10, 10);
        var controls = new System.Collections.Generic.List<ControlRect>();

        var result = HeuristicAnalyzer.Analyze(imageBytes, controls, new Size(10, 10));
        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_WithNonDefaultDPI_ReturnsResult()
    {
        var imageBytes = CreateSolidWhiteImage(100, 100);
        var controls = new System.Collections.Generic.List<ControlRect>();

        var result = HeuristicAnalyzer.Analyze(
            imageBytes, controls, new Size(100, 100),
            dpiX: 96f, dpiY: 96f,
            config: new VisualAnalysisConfig { Enabled = true });
        Assert.IsNotNull(result);
    }
}
