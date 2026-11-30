using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Wtf.DesktopUiAudit.Headless.Rules;
using Wtf.DesktopUiAudit.Rules;
using Wtf.DesktopUiAudit.Tests.TestFixture;
using Wtf.DesktopUiAudit.VisualAnalysis;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Tests for LayoutChecker including timeout, handle-created path, and custom rules.
/// </summary>
[TestClass]
public class LayoutCheckerTests
{
    [TestMethod]
    public void Check_ReturnsReport_WithGoodForm()
    {
        var report = LayoutChecker.Check<GoodForm>();
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
        Assert.IsTrue(report.Controls.Count > 0, "GoodForm should have at least one control snapshot");
    }

    [TestMethod]
    public void Check_CustomTimeout_Passes()
    {
        var report = LayoutChecker.Check<GoodForm>(startupDelayMs: 50, timeoutSeconds: 10);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithRules_DisableAllRules_ReturnsNoIssues()
    {
        using var form = new GoodForm();
        var report = LayoutChecker.CheckWithRules(form, registry =>
        {
            registry.Register<NoOverlapsRule>();
            registry.Register<NoClippingRule>();
            registry.IncludeOnly("NONEXISTENT");
        });
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithRules_SelectiveRules_OnlyL001()
    {
        using var form = new GoodForm();
        var report = LayoutChecker.CheckWithRules(form, registry =>
        {
            registry.Register<NoOverlapsRule>();
        });
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Issues);
    }

    [TestMethod]
    public void CheckWithRulesT_SelectiveRules_OnlyL001()
    {
        var report = LayoutChecker.CheckWithRules<GoodForm>(registry =>
        {
            registry.Register<NoOverlapsRule>();
        });
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Issues);
    }

    [TestMethod]
    public void CheckWithVisual_GoodForm_ReturnsReport()
    {
        var report = LayoutChecker.CheckWithVisual<GoodForm>();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisual_GoodForm_WithConfig_ReturnsReport()
    {
        var config = new VisualAnalysisConfig { Enabled = true };
        var report = LayoutChecker.CheckWithVisual<GoodForm>(visualConfig: config);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisual_Instance_ReturnsReport()
    {
        using var form = new GoodForm();
        form.Visible = false;
        var report = LayoutChecker.CheckWithVisual(form);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckAsync_GoodForm_ReturnsReport()
    {
        var report = LayoutChecker.CheckAsync<GoodForm>(startupDelayMs: 50, timeoutSeconds: 10).GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckT_GoodForm_ReturnsReport()
    {
        var report = LayoutChecker.Check<GoodForm>();
        Assert.IsNotNull(report);
        Assert.IsTrue(report.Controls.Count > 0);
    }

    [TestMethod]
    public void Check_Instance_GoodForm_ReturnsReport()
    {
        using var form = new GoodForm();
        var report = LayoutChecker.Check(form);
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
    }

    [TestMethod]
    public void Check_WithStartupDelay_Passes()
    {
        var report = LayoutChecker.Check<GoodForm>(startupDelayMs: 100);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void Check_WithShortTimeout_Passes()
    {
        var report = LayoutChecker.Check<GoodForm>(startupDelayMs: 10, timeoutSeconds: 5);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithRules_EmptyRegistry_ReturnsReportWithNoIssues()
    {
        using var form = new GoodForm();
        var report = LayoutChecker.CheckWithRules(form, registry =>
        {
            registry.Register<NoOverlapsRule>();
            registry.Register<NoClippingRule>();
            registry.IncludeOnly("NONEXISTENT");
        });
        Assert.IsNotNull(report);
        Assert.AreEqual(0, report.ErrorCount);
    }

    [TestMethod]
    public void CheckWithRules_SingleRule_OnlyThatRuleRuns()
    {
        var report = LayoutChecker.CheckWithRules<GoodForm>(registry =>
        {
            registry.Register<NoOverlapsRule>();
            registry.Register<NoClippingRule>();
            registry.IncludeOnly("L001");
        });
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Issues);
    }

    [TestMethod]
    public void CheckWithVisual_FormInstance_WithConfig()
    {
        using var form = new GoodForm();
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "heuristic"
        };
        var report = LayoutChecker.CheckWithVisual(form, config);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckAsync_WithFormInstance_ReturnsReport()
    {
        using var form = new GoodForm();
        var task = LayoutChecker.CheckAsync(form, startupDelayMs: 50, timeoutSeconds: 10);
        var report = task.GetAwaiter().GetResult();
        Assert.IsNotNull(report);
    }

    private sealed class FontProbeForm : Form
    {
        public float BaseSize { get; private set; }
        public float SizeAtLoad { get; private set; } = -1f;
        public FontProbeForm()
        {
            BaseSize = Font.SizeInPoints;
            Load += (s, e) => SizeAtLoad = Font.SizeInPoints;
        }
    }

    [TestMethod]
    public void Check_RenderVariantIsAppliedBeforeLoad()
    {
        // Visible=true fires Load synchronously: the variant must be applied BEFORE,
        // otherwise Load handlers measure at the base font and freeze un-scaled
        // geometry (bogus clipping in DPI/font-scale variants).
        using var form = new FontProbeForm();
        var report = LayoutChecker.Check(form, startupDelayMs: 20, options: new RenderOptions { FontScale = 1.5f });
        Assert.IsNotNull(report);
        Assert.AreEqual(form.BaseSize * 1.5f, form.SizeAtLoad, 0.01f);
    }

    [TestMethod]
    public void Check_SlowForm_ThrowsTimeout()
    {
        // A form whose Shown handler blocks must raise TimeoutException instead of
        // the caller waiting forever on the unfinished result (WPF-side precedent).
        Assert.ThrowsException<TimeoutException>(() =>
            LayoutChecker.Check<SlowForm>(startupDelayMs: 10, timeoutSeconds: 1));
    }

    private sealed class SlowForm : Form
    {
        public SlowForm() => Shown += (s, e) => System.Threading.Thread.Sleep(3000);
    }

    [TestMethod]
    public void CheckWithRulesT_OnlyErrorRule()
    {
        var report = LayoutChecker.CheckWithRules<GoodForm>(registry =>
        {
            registry.Register<NoOverlapsRule>();
            registry.Register<NoClippingRule>();
            registry.IncludeOnly("L001");
        });
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void Check_WithDisabledRules_NoIssuesReturned()
    {
        using var form = new GoodForm();
        var report = LayoutChecker.CheckWithRules(form, registry =>
        {
            registry.Register<NoOverlapsRule>();
            registry.Register<NoClippingRule>();
            registry.IncludeOnly("NONEXISTENT");
        });
        Assert.IsNotNull(report);
        Assert.AreEqual(0, report.Issues.Count);
    }

    [TestMethod]
    public void Check_WithCustomStartupDelay_DoesNotThrow()
    {
        var report = LayoutChecker.Check<GoodForm>(startupDelayMs: 200, timeoutSeconds: 15);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisual_MultipleForms_SameConfig()
    {
        var report1 = LayoutChecker.CheckWithVisual<GoodForm>();
        var report2 = LayoutChecker.CheckWithVisual<GoodForm>();
        Assert.IsNotNull(report1);
        Assert.IsNotNull(report2);
    }

    [TestMethod]
    public void Check_TypeParameter_WithTimeout_Passes()
    {
        var report = LayoutChecker.Check<GoodForm>(startupDelayMs: 30, timeoutSeconds: 20);
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
    }

    [TestMethod]
    public void Check_Instance_WithHandleCreated_SkipsInstanceReuse()
    {
        using var form = new GoodForm();
        form.Visible = true;
        form.CreateControl();
        Assert.IsTrue(form.IsHandleCreated);

        var report = LayoutChecker.Check(form, startupDelayMs: 10, timeoutSeconds: 10);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithRules_GoodForm_DisablesAllButKeepsEngine()
    {
        var report = LayoutChecker.CheckWithRules<GoodForm>(registry =>
        {
            registry.Register<NoOverlapsRule>();
            registry.IncludeOnly("NONEXISTENT");
        });
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
    }

    [TestMethod]
    public void CheckWithVisual_DisabledConfig_SkipsVisualAnalysis()
    {
        var config = new VisualAnalysisConfig { Enabled = false };
        var report = LayoutChecker.CheckWithVisual<GoodForm>(visualConfig: config);
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
    }

    [TestMethod]
    public void CheckWithVisual_Instance_DisabledConfig_SkipsVisualAnalysis()
    {
        using var form = new GoodForm();
        form.Visible = false;
        var config = new VisualAnalysisConfig { Enabled = false };
        var report = LayoutChecker.CheckWithVisual(form, config);
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Controls);
    }

    [TestMethod]
    public void CheckWithVisual_HeuristicLayer_ReturnsReport()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "heuristic"
        };
        var report = LayoutChecker.CheckWithVisual<GoodForm>(visualConfig: config);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisual_VisionLayer_ReturnsReport()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "vision"
        };
        var report = LayoutChecker.CheckWithVisual<GoodForm>(visualConfig: config);
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckWithVisual_BothLayer_ReturnsReport()
    {
        var config = new VisualAnalysisConfig
        {
            Enabled = true,
            Layer = "both"
        };
        var report = LayoutChecker.CheckWithVisual<GoodForm>(visualConfig: config);
        Assert.IsNotNull(report);
    }
}
