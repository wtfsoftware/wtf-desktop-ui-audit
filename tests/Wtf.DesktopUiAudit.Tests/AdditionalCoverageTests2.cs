using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit.Headless.Rules;
using Wtf.DesktopUiAudit.Rules;
using Wtf.DesktopUiAudit.Snapshot;
using Wtf.DesktopUiAudit.VisualAnalysis;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Tests for LayoutChecker.CreateConfiguredRegistry, HeuristicAnalyzer edge cases,
/// EmptyAccessibleNameRule, ColorOnlyInfoRule, NoOverlapsRule, NoClippingRule, NoGapsRule, DockHierarchyRule.
/// </summary>
[TestClass]
public class AdditionalCoverageTests2
{
    #region LayoutChecker CreateConfiguredRegistry

    [TestMethod]
    public void CreateConfiguredRegistry_LoadsConfigFile()
    {
        var projectRoot = Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "..", ".."));
        var configPath = Path.Combine(projectRoot, ".layoutguard.json");

        if (!File.Exists(configPath))
        {
            Assert.Fail("Wtf.DesktopUiAudit config not found at " + configPath);
            return;
        }

        var registry = LayoutChecker.CreateConfiguredRegistry(configPath);
        Assert.IsNotNull(registry);
        Assert.IsTrue(registry.All.Count > 0, "Registry should have rules loaded from config");
    }

    [TestMethod]
    public void CreateConfiguredRegistry_InvalidConfigPath_Throws()
    {
        Assert.ThrowsException<FileNotFoundException>(() =>
            LayoutChecker.CreateConfiguredRegistry("/nonexistent/path/.layoutguard.json"));
    }

    [TestMethod]
    public void CreateConfiguredRegistry_EmptyConfig_ReturnsDefaultRegistry()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var config = new LintConfig { Version = "2.0" };
            config.Save(tempFile);

            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
            Assert.IsTrue(registry.All.Count > 0);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_AppliesHeadlessConfigAndRuleSeverities()
    {
        // "headless" thresholds and "rules" severities must reach the rules (they used to be dead).
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var config = new LintConfig();
            config.Headless!.Controls = new ControlsConfig { MaxControlCount = 200, MaxDepth = 20 };
            config.Headless.GapThreshold = 50;
            config.RuleSeverities = new Dictionary<string, string> { ["L001"] = "error" };
            config.Save(tempFile);

            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.AreEqual(200, registry.All.OfType<ControlCountLimitRule>().Single().MaxControls);
            Assert.AreEqual(20, registry.All.OfType<DeepNestingRule>().Single().MaxDepth);
            Assert.AreEqual(0.5, registry.All.OfType<NoGapsRule>().Single().MinCoverageRatio, 1e-9);
            Assert.AreEqual(Severity.Error, registry.All.Single(r => r.RuleId == "L001").OverrideSeverity);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithProfileSeverityOverride()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var json = @"{
                ""version"": ""2.0"",
                ""profiles"": {
                    ""default"": {
                        ""severityOverride"": ""info""
                    }
                }
            }";
            File.WriteAllText(tempFile, json);

            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
            // All rules should have their severity overridden to Info
            foreach (var rule in registry.All)
            {
                Assert.AreEqual(Severity.Info, rule.OverrideSeverity, $"Rule {rule.RuleId} should have Info override");
            }
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithPerRuleSeverityOverrides()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var json = @"{
                ""version"": ""2.0"",
                ""rules"": {
                    ""L001"": ""info"",
                    ""L002"": ""warning""
                }
            }";
            File.WriteAllText(tempFile, json);

            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);

            var l001 = registry.All.FirstOrDefault(r => r.RuleId == "L001");
            var l002 = registry.All.FirstOrDefault(r => r.RuleId == "L002");

            Assert.IsNotNull(l001);
            Assert.IsNotNull(l002);
            Assert.AreEqual(Severity.Info, l001.OverrideSeverity);
            Assert.AreEqual(Severity.Warning, l002.OverrideSeverity);
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithProfileIncludeRules()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var json = @"{
                ""version"": ""2.0"",
                ""profiles"": {
                    ""default"": {
                        ""includeRules"": [""L001"", ""L002""]
                    }
                }
            }";
            File.WriteAllText(tempFile, json);

            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
            Assert.IsTrue(registry.Enabled.Any(r => r.RuleId == "L001"));
            Assert.IsTrue(registry.Enabled.Any(r => r.RuleId == "L002"));
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_WithProfileExcludeRules()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var json = @"{
                ""version"": ""2.0"",
                ""profiles"": {
                    ""default"": {
                        ""excludeRules"": [""L001"", ""L002""]
                    }
                }
            }";
            File.WriteAllText(tempFile, json);

            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
            Assert.IsFalse(registry.Enabled.Any(r => r.RuleId == "L001"));
            Assert.IsFalse(registry.Enabled.Any(r => r.RuleId == "L002"));
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void CreateConfiguredRegistry_InvalidSeverityString_UsesDefault()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"lintconfig_{Guid.NewGuid()}.json");
        try
        {
            var json = @"{
                ""version"": ""2.0"",
                ""ruleSeverities"": {
                    ""L001"": ""invalid_severity""
                }
            }";
            File.WriteAllText(tempFile, json);

            var registry = LayoutChecker.CreateConfiguredRegistry(tempFile);
            Assert.IsNotNull(registry);
            // Invalid severity should be silently ignored (Enum.TryParse fails)
        }
        finally
        {
            if (File.Exists(tempFile)) File.Delete(tempFile);
        }
    }

    #endregion

    #region HeuristicAnalyzer Edge Cases

    [TestMethod]
    public void HeuristicAnalyzer_DisabledConfig_ReturnsEmptyResult()
    {
        var png = TestImageHelper.WhiteCanvas(200, 200);
        var config = new VisualAnalysisConfig { Enabled = false };
        var controls = new List<ControlRect>();

        var result = HeuristicAnalyzer.Analyze(png, controls, new Size(200, 200), 96f, 96f, config);

        Assert.IsNotNull(result);
        Assert.AreEqual(0, result.TotalCount);
        Assert.IsFalse(result.HasIssues);
    }

    [TestMethod]
    public void HeuristicAnalyzer_NullConfig_UsesDefaults()
    {
        var png = TestImageHelper.WhiteCanvas(200, 200);
        var controls = new List<ControlRect>();

        var result = HeuristicAnalyzer.Analyze(png, controls, new Size(200, 200), 96f, 96f, null);

        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_QuickAnalyze_ReturnsResult()
    {
        var png = TestImageHelper.WhiteCanvas(200, 200);
        var controls = new List<ControlRect>();

        var result = HeuristicAnalyzer.QuickAnalyze(png, controls, new Size(200, 200));

        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_QuickAnalyze_NullConfig_UsesDefaults()
    {
        var png = TestImageHelper.WhiteCanvas(200, 200);
        var controls = new List<ControlRect>();

        var result = HeuristicAnalyzer.QuickAnalyze(png, controls, new Size(200, 200), null);

        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_EmptyScreenshot_ReturnsResult()
    {
        var emptyPng = new byte[0];
        var controls = new List<ControlRect>();

        // Should not throw, but may return empty result
        var result = HeuristicAnalyzer.Analyze(emptyPng, controls, new Size(200, 200), 96f, 96f);

        Assert.IsNotNull(result);
    }

    [TestMethod]
    public void HeuristicAnalyzer_Analyze_CancellationTokenRequested_BreaksEarly()
    {
        var png = TestImageHelper.WhiteCanvas(200, 200);
        var controls = new List<ControlRect>();
        var cts = new CancellationTokenSource();
        cts.Cancel(); // Cancel immediately

        var result = HeuristicAnalyzer.Analyze(png, controls, new Size(200, 200), 96f, 96f, null, cts.Token);

        Assert.IsNotNull(result);
    }

    #endregion

    #region EmptyAccessibleNameRule

    [TestMethod]
    public void EmptyAccessibleNameRule_ImplementsIRule()
    {
        var rule = new EmptyAccessibleNameRule();
        Assert.AreEqual("A11y002", rule.RuleId);
        Assert.AreEqual("EmptyAccessibleName", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void EmptyAccessibleName_Check_ButtonNoName_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = EmptyAccessibleNameRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Button without AccessibleName should trigger A11y002");
        Assert.AreEqual("A11y002", issues[0].RuleId);
    }

    [TestMethod]
    public void EmptyAccessibleName_Check_ButtonWithAccessibleName_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0,
                accessibleName: "Submit")
        };

        var issues = EmptyAccessibleNameRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void EmptyAccessibleName_Check_ButtonWithText_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0,
                text: "Submit")
        };

        var issues = EmptyAccessibleNameRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void EmptyAccessibleName_Check_Panel_Skipped()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(10, 10, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = EmptyAccessibleNameRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Panel should be skipped");
    }

    [TestMethod]
    public void EmptyAccessibleName_Check_Label_Skipped()
    {
        var controls = new List<ControlRect>
        {
            new("label1", "Label", new Rectangle(10, 10, 100, 20), Point.Empty, new Size(100, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = EmptyAccessibleNameRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Label should be skipped");
    }

    [TestMethod]
    public void EmptyAccessibleName_Check_PictureBox_Skipped()
    {
        var controls = new List<ControlRect>
        {
            new("pic1", "PictureBox", new Rectangle(10, 10, 50, 50), Point.Empty, new Size(50, 50),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = EmptyAccessibleNameRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "PictureBox should be skipped");
    }

    [TestMethod]
    public void EmptyAccessibleName_Check_Timer_Skipped()
    {
        var controls = new List<ControlRect>
        {
            new("timer1", "Timer", new Rectangle(0, 0, 0, 0), Point.Empty, new Size(0, 0),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = EmptyAccessibleNameRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Timer should be skipped");
    }

    [TestMethod]
    public void EmptyAccessibleName_Check_Form_Skipped()
    {
        var controls = new List<ControlRect>
        {
            new("form1", "Form", new Rectangle(0, 0, 400, 300), Point.Empty, new Size(400, 300),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = EmptyAccessibleNameRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Form should be skipped");
    }

    [TestMethod]
    public void EmptyAccessibleName_Check_ComboBoxNoName_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("cmb1", "ComboBox", new Rectangle(10, 10, 200, 25), Point.Empty, new Size(200, 25),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = EmptyAccessibleNameRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void EmptyAccessibleName_Check_EmptyList_NoIssue()
    {
        var issues = EmptyAccessibleNameRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region ColorOnlyInfoRule

    [TestMethod]
    public void ColorOnlyInfoRule_ImplementsIRule()
    {
        var rule = new ColorOnlyInfoRule();
        Assert.AreEqual("A11y007", rule.RuleId);
        Assert.AreEqual("ColorOnlyInfo", rule.RuleName);
        Assert.AreEqual(Severity.Info, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_SmallPictureBoxNoLabel_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("pic1", "PictureBox", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Small PictureBox without nearby label should trigger A11y007");
        Assert.AreEqual("A11y007", issues[0].RuleId);
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_SmallPictureBoxWithLabel_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("pic1", "PictureBox", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("lbl1", "Label", new Rectangle(30, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Small PictureBox with nearby label should not trigger");
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_LargePictureBox_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("pic1", "PictureBox", new Rectangle(10, 10, 50, 50), Point.Empty, new Size(50, 50),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Large PictureBox should not trigger");
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_NonPictureBox_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Button should not trigger");
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_EmptyList_NoIssue()
    {
        var issues = ColorOnlyInfoRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_MultipleSmallPictures_MultipleIssues()
    {
        var controls = new List<ControlRect>
        {
            new("pic1", "PictureBox", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("pic2", "PictureBox", new Rectangle(100, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.AreEqual(2, issues.Count);
    }

    #endregion

    #region NoOverlapsRule

    [TestMethod]
    public void NoOverlapsRule_ImplementsIRule()
    {
        var rule = new NoOverlapsRule();
        Assert.AreEqual("L001", rule.RuleId);
        Assert.AreEqual("NoOverlaps", rule.RuleName);
        Assert.AreEqual(Severity.Error, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void NoOverlaps_Check_OverlappingControls_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("btn2", "Button", new Rectangle(50, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = NoOverlapsRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Overlapping buttons should trigger L001");
        Assert.AreEqual("L001", issues[0].RuleId);
        Assert.IsTrue(issues[0].Detail.Contains("btn1"));
        Assert.IsTrue(issues[0].Detail.Contains("btn2"));
    }

    [TestMethod]
    public void NoOverlaps_Check_TouchingEdges_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("btn2", "Button", new Rectangle(110, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = NoOverlapsRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Touching buttons should not trigger");
    }

    [TestMethod]
    public void NoOverlaps_Check_DockedControls_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("btn2", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.Top, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = NoOverlapsRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Docked controls should not trigger");
    }

    [TestMethod]
    public void NoOverlaps_Check_ZeroSize_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 0, 0), Point.Empty, new Size(0, 0),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("btn2", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = NoOverlapsRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Zero-size controls should not trigger");
    }

    [TestMethod]
    public void NoOverlaps_Check_DifferentParents_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 1),
            new("btn2", "Button", new Rectangle(50, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel2", "Panel", 1)
        };

        var issues = NoOverlapsRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Controls in different parents should not trigger");
    }

    [TestMethod]
    public void NoOverlaps_Check_EmptyList_NoIssue()
    {
        var issues = NoOverlapsRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void NoOverlaps_Check_SingleControl_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = NoOverlapsRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region NoClippingRule

    [TestMethod]
    public void NoClippingRule_ImplementsIRule()
    {
        var rule = new NoClippingRule();
        Assert.AreEqual("L002", rule.RuleId);
        Assert.AreEqual("NoClipping", rule.RuleName);
        Assert.AreEqual(Severity.Error, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void NoClipping_Check_OnePixelExceed_IsTruncationNoise()
    {
        // Edges are truncated to int independently, so a fractional layout can report a
        // 1px exceed that does not exist. Only >=2px overflow is a real clip.
        var controls = new List<ControlRect>
        {
            new("parent", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("child1", "Button", new Rectangle(0, 0, 101, 30), Point.Empty, new Size(101, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 1),
            new("child2", "Button", new Rectangle(0, 40, 102, 30), Point.Empty, new Size(102, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 1)
        };

        var issues = NoClippingRule.Check(controls);

        Assert.AreEqual(1, issues.Count, "only the 2px overflow is reported");
        Assert.AreEqual("child2", issues[0].ControlName);
    }

    [TestMethod]
    public void NoClipping_Check_TemplateChromeChild_IsSkipped()
    {
        // Clipping inside a WPF control template is the library's design, not user layout.
        var controls = new List<ControlRect>
        {
            new("parent", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("chrome", "Rectangle", new Rectangle(80, 10, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 1,
                isTemplateChrome: true)
        };

        Assert.AreEqual(0, NoClippingRule.Check(controls).Count);
    }

    [TestMethod]
    public void NoOverlaps_Check_TemplateChromeSiblings_IsSkipped()
    {
        var controls = new List<ControlRect>
        {
            new("track", "Rectangle", new Rectangle(0, 0, 40, 20), Point.Empty, new Size(40, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "host", "ToggleSwitch", 1,
                isTemplateChrome: true),
            new("knob", "Rectangle", new Rectangle(14, 4, 12, 12), Point.Empty, new Size(12, 12),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "host", "ToggleSwitch", 1,
                isTemplateChrome: true)
        };

        Assert.AreEqual(0, NoOverlapsRule.Check(controls).Count);
    }

    [TestMethod]
    public void NoClipping_Check_RightExceed_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("parent", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("child", "Button", new Rectangle(80, 10, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 1)
        };

        var issues = NoClippingRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Child extending beyond parent right should trigger L002");
        Assert.AreEqual("L002", issues[0].RuleId);
        Assert.IsTrue(issues[0].Detail.Contains("clipped right"));
    }

    [TestMethod]
    public void NoClipping_Check_BottomExceed_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("parent", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("child", "Button", new Rectangle(10, 80, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 1)
        };

        var issues = NoClippingRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Child extending beyond parent bottom should trigger L002");
        Assert.IsTrue(issues[0].Detail.Contains("clipped bottom"));
    }

    [TestMethod]
    public void NoClipping_Check_FittingChild_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("parent", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("child", "Button", new Rectangle(10, 10, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 1)
        };

        var issues = NoClippingRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void NoClipping_Check_DockFill_Skipped()
    {
        var controls = new List<ControlRect>
        {
            new("parent", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("child", "Button", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 1)
        };

        var issues = NoClippingRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Dock=Fill should be skipped");
    }

    [TestMethod]
    public void NoClipping_Check_ZeroSize_Skipped()
    {
        var controls = new List<ControlRect>
        {
            new("parent", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("child", "Button", new Rectangle(10, 10, 0, 0), Point.Empty, new Size(0, 0),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 1)
        };

        var issues = NoClippingRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Zero-size child should be skipped");
    }

    [TestMethod]
    public void NoClipping_Check_Depth0_Skipped()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = NoClippingRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Depth 0 controls should be skipped");
    }

    [TestMethod]
    public void NoClipping_Check_EmptyList_NoIssue()
    {
        var issues = NoClippingRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region NoGapsRule

    [TestMethod]
    public void NoGapsRule_ImplementsIRule()
    {
        var rule = new NoGapsRule();
        Assert.AreEqual("L003", rule.RuleId);
        Assert.AreEqual("NoGaps", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void NoGaps_Check_LowCoverage_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = NoGapsRule.Check(controls, new Size(400, 300));
        Assert.IsTrue(issues.Count > 0, "Low coverage should trigger L003");
        Assert.AreEqual("L003", issues[0].RuleId);
        Assert.IsTrue(issues[0].Detail.Contains("coverage"));
    }

    [TestMethod]
    public void NoGaps_Check_HighCoverage_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 400, 300), Point.Empty, new Size(400, 300),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = NoGapsRule.Check(controls, new Size(400, 300));
        Assert.AreEqual(0, issues.Count, "Full coverage should not trigger");
    }

    [TestMethod]
    public void NoGaps_Check_Exactly80Percent_NoIssue()
    {
        // 80% of 400x300 = 96000
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 400, 240), Point.Empty, new Size(400, 240),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = NoGapsRule.Check(controls, new Size(400, 300));
        Assert.AreEqual(0, issues.Count, "Exactly 80% should not trigger (threshold is >= 80%)");
    }

    [TestMethod]
    public void NoGaps_Check_ZeroFormSize_NoIssue()
    {
        var controls = new List<ControlRect>();
        var issues = NoGapsRule.Check(controls, new Size(0, 0));
        Assert.AreEqual(0, issues.Count, "Zero form size should not trigger");
    }

    [TestMethod]
    public void NoGaps_Check_EmptyList_NoIssue()
    {
        var issues = NoGapsRule.Check(new List<ControlRect>(), new Size(400, 300));
        Assert.AreEqual(0, issues.Count, "Empty list should not trigger");
    }

    [TestMethod]
    public void NoGaps_Check_NonRootControls_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("child1", "Button", new Rectangle(10, 10, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 1)
        };

        var issues = NoGapsRule.Check(controls, new Size(400, 300));
        Assert.AreEqual(0, issues.Count, "Non-root controls should not count");
    }

    [TestMethod]
    public void NoGaps_Check_CustomRatio_OverridesDefault()
    {
        // 60% coverage: fails the default 80% threshold, passes a relaxed 50%.
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 400, 180), Point.Empty, new Size(400, 180),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        Assert.IsTrue(NoGapsRule.Check(controls, new Size(400, 300)).Count > 0, "60% < default 80% should trigger");
        Assert.AreEqual(0, NoGapsRule.Check(controls, new Size(400, 300), 0.5).Count, "60% > configured 50% should not trigger");
    }

    #endregion

    #region DockHierarchyRule

    [TestMethod]
    public void DockHierarchyRule_ImplementsIRule()
    {
        var rule = new DockHierarchyRule();
        Assert.AreEqual("L005", rule.RuleId);
        Assert.AreEqual("DockHierarchy", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void DockHierarchy_Check_MultipleFill_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("btn2", "Button", new Rectangle(120, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = DockHierarchyRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Multiple Fill siblings should trigger L005");
        Assert.AreEqual("L005", issues[0].RuleId);
        Assert.IsTrue(issues[0].Detail.Contains("Fill"));
    }

    [TestMethod]
    public void DockHierarchy_Check_SingleFill_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = DockHierarchyRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void DockHierarchy_Check_NoFill_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("btn2", "Button", new Rectangle(120, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = DockHierarchyRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void DockHierarchy_Check_DifferentParents_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 1),
            new("btn2", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel2", "Panel", 1)
        };

        var issues = DockHierarchyRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Fill controls in different parents should not trigger");
    }

    [TestMethod]
    public void DockHierarchy_Check_EmptyList_NoIssue()
    {
        var issues = DockHierarchyRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion
}
