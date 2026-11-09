using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector.Headless.Rules;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Unit tests for remaining headless rules not covered by existing test files.
/// Covers: ZoomDistortion, RenderTimeLimit, LargeControlCount, DeepNesting,
/// LowContrastColor, SmallInteractiveTarget, FontTooSmall, TabStopOnDisabled,
/// MissingLabel, ScrollAccessible, AutoSizeCorrect, MinimumSize, TlpOverflow, TlpAutoSizeConflict, ControlCountLimit.
/// </summary>
[TestClass]
public class RemainingHeadlessRuleTests
{
    #region ZoomDistortionRule

    [TestMethod]
    public void ZoomDistortionRule_ImplementsIRule()
    {
        var rule = new ZoomDistortionRule();
        Assert.AreEqual("A11y010", rule.RuleId);
        Assert.AreEqual("ZoomDistortion", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void ZoomDistortion_Check_SmallButton_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 30, 20), Point.Empty, new Size(30, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ZoomDistortionRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Small Button should trigger ZoomDistortion");
        Assert.AreEqual("A11y010", issues[0].RuleId);
    }

    [TestMethod]
    public void ZoomDistortion_Check_SmallLabel_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("lbl1", "Label", new Rectangle(10, 10, 20, 15), Point.Empty, new Size(20, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ZoomDistortionRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Small Label should trigger ZoomDistortion");
    }

    [TestMethod]
    public void ZoomDistortion_Check_LargeButton_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 50), Point.Empty, new Size(100, 50),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ZoomDistortionRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Large Button should not trigger ZoomDistortion");
    }

    [TestMethod]
    public void ZoomDistortion_Check_NonTextType_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(10, 10, 20, 15), Point.Empty, new Size(20, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ZoomDistortionRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Panel should not trigger ZoomDistortion");
    }

    [TestMethod]
    public void ZoomDistortion_Check_BorderWidth40_Height30_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 40, 30), Point.Empty, new Size(40, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ZoomDistortionRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Button at exactly 40x30 should not trigger");
    }

    [TestMethod]
    public void ZoomDistortion_Check_EmptyList_NoIssue()
    {
        var issues = ZoomDistortionRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region RenderTimeLimitRule

    [TestMethod]
    public void RenderTimeLimitRule_ImplementsIRule()
    {
        var rule = new RenderTimeLimitRule();
        Assert.AreEqual("PERF002", rule.RuleId);
        Assert.AreEqual("RenderTimeLimit", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void RenderTimeLimit_Check_OverLimit_ReturnsIssue()
    {
        var controls = new List<ControlRect>();
        var issues = RenderTimeLimitRule.Check(controls, 600);
        Assert.IsTrue(issues.Count > 0, "600ms should trigger RenderTimeLimit");
        Assert.AreEqual("PERF002", issues[0].RuleId);
        Assert.IsTrue(issues[0].Detail.Contains("600ms"));
    }

    [TestMethod]
    public void RenderTimeLimit_Check_UnderLimit_NoIssue()
    {
        var controls = new List<ControlRect>();
        var issues = RenderTimeLimitRule.Check(controls, 400);
        Assert.AreEqual(0, issues.Count, "400ms should not trigger RenderTimeLimit");
    }

    [TestMethod]
    public void RenderTimeLimit_Check_Exactly500_NoIssue()
    {
        var controls = new List<ControlRect>();
        var issues = RenderTimeLimitRule.Check(controls, 500);
        Assert.AreEqual(0, issues.Count, "Exactly 500ms should not trigger (limit is >500)");
    }

    [TestMethod]
    public void RenderTimeLimit_Check_ZeroTime_NoIssue()
    {
        var controls = new List<ControlRect>();
        var issues = RenderTimeLimitRule.Check(controls, 0);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void RenderTimeLimit_Check_VeryHighTime_ReturnsIssue()
    {
        var controls = new List<ControlRect>();
        var issues = RenderTimeLimitRule.Check(controls, 5000);
        Assert.IsTrue(issues.Count > 0);
        Assert.IsTrue(issues[0].Detail.Contains("5000ms"));
    }

    #endregion

    #region LargeControlCountRule

    [TestMethod]
    public void LargeControlCountRule_ImplementsIRule()
    {
        var rule = new LargeControlCountRule();
        Assert.AreEqual("PERF004", rule.RuleId);
        Assert.AreEqual("LargeControlCount", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void LargeControlCount_Check_Over50SameType_ReturnsIssue()
    {
        var controls = new List<ControlRect>();
        for (int i = 0; i < 51; i++)
        {
            controls.Add(new ControlRect(
                $"btn{i}", "Button", new Rectangle(i * 5, 0, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0));
        }

        var issues = LargeControlCountRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "51 Buttons should trigger LargeControlCount");
        Assert.AreEqual("PERF004", issues[0].RuleId);
        Assert.IsTrue(issues[0].Detail.Contains("51"));
    }

    [TestMethod]
    public void LargeControlCount_Check_Exactly50_NoIssue()
    {
        var controls = new List<ControlRect>();
        for (int i = 0; i < 50; i++)
        {
            controls.Add(new ControlRect(
                $"btn{i}", "Button", new Rectangle(i * 5, 0, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0));
        }

        var issues = LargeControlCountRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Exactly 50 Buttons should not trigger");
    }

    [TestMethod]
    public void LargeControlCount_Check_MultipleTypes_MultipleIssues()
    {
        var controls = new List<ControlRect>();
        for (int i = 0; i < 51; i++)
        {
            controls.Add(new ControlRect($"btn{i}", "Button", Rectangle.Empty, Point.Empty, Size.Empty,
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0));
            controls.Add(new ControlRect($"lbl{i}", "Label", Rectangle.Empty, Point.Empty, Size.Empty,
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0));
        }

        var issues = LargeControlCountRule.Check(controls);
        Assert.AreEqual(2, issues.Count, "Both Button and Label should trigger");
    }

    [TestMethod]
    public void LargeControlCount_Check_EmptyList_NoIssue()
    {
        var issues = LargeControlCountRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region DeepNestingRule

    [TestMethod]
    public void DeepNestingRule_ImplementsIRule()
    {
        var rule = new DeepNestingRule();
        Assert.AreEqual("PERF003", rule.RuleId);
        Assert.AreEqual("DeepNesting", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void DeepNesting_Check_DeepControl_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("deep1", "Panel", Rectangle.Empty, Point.Empty, Size.Empty,
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 10)
        };

        var issues = DeepNestingRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Depth 10 should trigger DeepNesting");
        Assert.AreEqual("PERF003", issues[0].RuleId);
        Assert.IsTrue(issues[0].Detail.Contains("10"));
    }

    [TestMethod]
    public void DeepNesting_Check_Exactly8_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("ctrl1", "Panel", Rectangle.Empty, Point.Empty, Size.Empty,
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 8)
        };

        var issues = DeepNestingRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Depth 8 should not trigger (limit is >8)");
    }

    [TestMethod]
    public void DeepNesting_Check_SingleControl_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("ctrl1", "Button", Rectangle.Empty, Point.Empty, Size.Empty,
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = DeepNestingRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void DeepNesting_Check_MultipleControls_ReturnsDeepest()
    {
        var controls = new List<ControlRect>
        {
            new("shallow", "Button", Rectangle.Empty, Point.Empty, Size.Empty,
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 2),
            new("deep", "Panel", Rectangle.Empty, Point.Empty, Size.Empty,
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "parent", "Panel", 12)
        };

        var issues = DeepNestingRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
        Assert.AreEqual("deep", issues[0].ControlName);
    }

    [TestMethod]
    public void DeepNesting_Check_EmptyList_NoIssue()
    {
        var issues = DeepNestingRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region LowContrastColorRule

    [TestMethod]
    public void LowContrastColorRule_ImplementsIRule()
    {
        var rule = new LowContrastColorRule();
        Assert.AreEqual("A11y003", rule.RuleId);
        Assert.AreEqual("LowContrastColor", rule.RuleName);
        Assert.AreEqual(Severity.Error, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void LowContrastColor_Check_TextType_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("lbl1", "Label", new Rectangle(10, 10, 100, 20), Point.Empty, new Size(100, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = LowContrastColorRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Label should trigger LowContrastColor");
        Assert.AreEqual("A11y003", issues[0].RuleId);
    }

    [TestMethod]
    public void LowContrastColor_Check_Button_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = LowContrastColorRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void LowContrastColor_Check_TextBox_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("txt1", "TextBox", new Rectangle(10, 10, 200, 25), Point.Empty, new Size(200, 25),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = LowContrastColorRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void LowContrastColor_Check_NonTextType_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(10, 10, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = LowContrastColorRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Panel should not trigger LowContrastColor");
    }

    [TestMethod]
    public void LowContrastColor_Check_EmptyList_NoIssue()
    {
        var issues = LowContrastColorRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void LowContrastColor_Check_MultipleTextTypes_MultipleIssues()
    {
        var controls = new List<ControlRect>
        {
            new("lbl1", "Label", new Rectangle(10, 10, 100, 20), Point.Empty, new Size(100, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("btn1", "Button", new Rectangle(10, 40, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("txt1", "TextBox", new Rectangle(10, 80, 200, 25), Point.Empty, new Size(200, 25),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = LowContrastColorRule.Check(controls);
        Assert.AreEqual(3, issues.Count);
    }

    #endregion

    #region SmallInteractiveTargetRule

    [TestMethod]
    public void SmallInteractiveTargetRule_ImplementsIRule()
    {
        var rule = new SmallInteractiveTargetRule();
        Assert.AreEqual("A11y004", rule.RuleId);
        Assert.AreEqual("SmallInteractiveTarget", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void SmallInteractiveTarget_Check_SmallButton_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 20, 15), Point.Empty, new Size(20, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = SmallInteractiveTargetRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "20x15 Button should trigger SmallInteractiveTarget");
        Assert.AreEqual("A11y004", issues[0].RuleId);
    }

    [TestMethod]
    public void SmallInteractiveTarget_Check_Exact24x24_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 24, 24), Point.Empty, new Size(24, 24),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = SmallInteractiveTargetRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "24x24 Button should not trigger");
    }

    [TestMethod]
    public void SmallInteractiveTarget_Check_25x20_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 25, 20), Point.Empty, new Size(25, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = SmallInteractiveTargetRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "25x20 Button should trigger (height < 24)");
    }

    [TestMethod]
    public void SmallInteractiveTarget_Check_NonInteractive_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(10, 10, 10, 10), Point.Empty, new Size(10, 10),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = SmallInteractiveTargetRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Panel should not trigger SmallInteractiveTarget");
    }

    [TestMethod]
    public void SmallInteractiveTarget_Check_ZeroSize_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 0, 0), Point.Empty, new Size(0, 0),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = SmallInteractiveTargetRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Zero-size Button should not trigger");
    }

    [TestMethod]
    public void SmallInteractiveTarget_Check_CheckBox_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("chk1", "CheckBox", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = SmallInteractiveTargetRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void SmallInteractiveTarget_Check_EmptyList_NoIssue()
    {
        var issues = SmallInteractiveTargetRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region FontTooSmallRule

    [TestMethod]
    public void FontTooSmallRule_ImplementsIRule()
    {
        var rule = new FontTooSmallRule();
        Assert.AreEqual("A11y006", rule.RuleId);
        Assert.AreEqual("FontTooSmall", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void FontTooSmall_Check_SmallFont_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("lbl1", "Label", new Rectangle(10, 10, 100, 20), Point.Empty, new Size(100, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0,
                fontSize: 7f)
        };

        var issues = FontTooSmallRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "7pt Label should trigger FontTooSmall");
        Assert.AreEqual("A11y006", issues[0].RuleId);
    }

    [TestMethod]
    public void FontTooSmall_Check_Exactly9pt_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("lbl1", "Label", new Rectangle(10, 10, 100, 20), Point.Empty, new Size(100, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0,
                fontSize: 9f)
        };

        var issues = FontTooSmallRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "9pt Label should not trigger");
    }

    [TestMethod]
    public void FontTooSmall_Check_ZeroFont_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("lbl1", "Label", new Rectangle(10, 10, 100, 20), Point.Empty, new Size(100, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0,
                fontSize: 0f)
        };

        var issues = FontTooSmallRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Zero font size should not trigger");
    }

    [TestMethod]
    public void FontTooSmall_Check_NonTextType_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(10, 10, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0,
                fontSize: 5f)
        };

        var issues = FontTooSmallRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Panel should not trigger FontTooSmall");
    }

    [TestMethod]
    public void FontTooSmall_Check_EmptyList_NoIssue()
    {
        var issues = FontTooSmallRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region TabStopOnDisabledRule

    [TestMethod]
    public void TabStopOnDisabledRule_ImplementsIRule()
    {
        var rule = new TabStopOnDisabledRule();
        Assert.AreEqual("A11y009", rule.RuleId);
        Assert.AreEqual("TabStopOnDisabled", rule.RuleName);
        Assert.AreEqual(Severity.Info, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void TabStopOnDisabled_Check_DisabledWithTabStop_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, false, "form1", "Form", 0,
                tabStop: true)
        };

        var issues = TabStopOnDisabledRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Disabled control with TabStop should trigger");
        Assert.AreEqual("A11y009", issues[0].RuleId);
    }

    [TestMethod]
    public void TabStopOnDisabled_Check_EnabledWithTabStop_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0,
                tabStop: true)
        };

        var issues = TabStopOnDisabledRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Enabled control with TabStop should not trigger");
    }

    [TestMethod]
    public void TabStopOnDisabled_Check_DisabledWithoutTabStop_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, false, "form1", "Form", 0,
                tabStop: false)
        };

        var issues = TabStopOnDisabledRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Disabled control without TabStop should not trigger");
    }

    [TestMethod]
    public void TabStopOnDisabled_Check_EmptyList_NoIssue()
    {
        var issues = TabStopOnDisabledRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region MissingLabelRule

    [TestMethod]
    public void MissingLabelRule_ImplementsIRule()
    {
        var rule = new MissingLabelRule();
        Assert.AreEqual("A11y005", rule.RuleId);
        Assert.AreEqual("MissingLabel", rule.RuleName);
        Assert.AreEqual(Severity.Error, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void MissingLabel_Check_TextBoxWithoutLabel_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("txtName", "TextBox", new Rectangle(100, 10, 200, 25), Point.Empty, new Size(200, 25),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = MissingLabelRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "TextBox without label should trigger MissingLabel");
        Assert.AreEqual("A11y005", issues[0].RuleId);
    }

    [TestMethod]
    public void MissingLabel_Check_TextBoxWithNamingConvention_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("lblName", "Label", new Rectangle(10, 10, 80, 20), Point.Empty, new Size(80, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("txtName", "TextBox", new Rectangle(100, 10, 200, 25), Point.Empty, new Size(200, 25),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = MissingLabelRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "TextBox with lbl naming convention should not trigger");
    }

    [TestMethod]
    public void MissingLabel_Check_TextBoxWithAccessibleName_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("txtName", "TextBox", new Rectangle(100, 10, 200, 25), Point.Empty, new Size(200, 25),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0,
                accessibleName: "Enter your name")
        };

        var issues = MissingLabelRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "TextBox with AccessibleName should not trigger");
    }

    [TestMethod]
    public void MissingLabel_Check_ComboBoxWithoutLabel_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("cmb1", "ComboBox", new Rectangle(100, 10, 200, 25), Point.Empty, new Size(200, 25),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = MissingLabelRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void MissingLabel_Check_EmptyList_NoIssue()
    {
        var issues = MissingLabelRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region ScrollAccessibleRule

    [TestMethod]
    public void ScrollAccessibleRule_ImplementsIRule()
    {
        var rule = new ScrollAccessibleRule();
        Assert.AreEqual("L004", rule.RuleId);
        Assert.AreEqual("ScrollAccessible", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void ScrollAccessible_Check_OverflowingPanel_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 200, 100), Point.Empty, new Size(200, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(0, 0, 50, 80), Point.Empty, new Size(50, 80),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 1),
            new("btn2", "Button", new Rectangle(0, 70, 50, 80), Point.Empty, new Size(50, 80),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 1)
        };

        var issues = ScrollAccessibleRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Panel with overflowing children should trigger ScrollAccessible");
        Assert.AreEqual("L004", issues[0].RuleId);
    }

    [TestMethod]
    public void ScrollAccessible_Check_FittingPanel_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(0, 0, 50, 50), Point.Empty, new Size(50, 50),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 1)
        };

        var issues = ScrollAccessibleRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Panel with fitting children should not trigger");
    }

    [TestMethod]
    public void ScrollAccessible_Check_NonContainer_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(0, 0, 50, 80), Point.Empty, new Size(50, 80),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ScrollAccessibleRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Button should not trigger ScrollAccessible");
    }

    [TestMethod]
    public void ScrollAccessible_Check_EmptyList_NoIssue()
    {
        var issues = ScrollAccessibleRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region AutoSizeCorrectRule

    [TestMethod]
    public void AutoSizeCorrectRule_ImplementsIRule()
    {
        var rule = new AutoSizeCorrectRule();
        Assert.AreEqual("L006", rule.RuleId);
        Assert.AreEqual("AutoSizeCorrect", rule.RuleName);
        Assert.AreEqual(Severity.Info, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void AutoSizeCorrect_Check_ZeroSize_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 0, 0), Point.Empty, new Size(0, 0),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = AutoSizeCorrectRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Zero-size control should trigger AutoSizeCorrect");
        Assert.AreEqual("L006", issues[0].RuleId);
    }

    [TestMethod]
    public void AutoSizeCorrect_Check_NegativeSize_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, -10, -5), Point.Empty, new Size(-10, -5),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = AutoSizeCorrectRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Negative-size control should trigger AutoSizeCorrect");
    }

    [TestMethod]
    public void AutoSizeCorrect_Check_ValidSize_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = AutoSizeCorrectRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Valid-size control should not trigger");
    }

    [TestMethod]
    public void AutoSizeCorrect_Check_EmptyList_NoIssue()
    {
        var issues = AutoSizeCorrectRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region MinimumSizeRule

    [TestMethod]
    public void MinimumSizeRule_ImplementsIRule()
    {
        var rule = new MinimumSizeRule();
        Assert.AreEqual("L007", rule.RuleId);
        Assert.AreEqual("MinimumSize", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void MinimumSize_Check_SmallInteractive_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 20, 20), Point.Empty, new Size(20, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = MinimumSizeRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "20x20 Button should trigger MinimumSize");
        Assert.AreEqual("L007", issues[0].RuleId);
    }

    [TestMethod]
    public void MinimumSize_Check_Exact24x24_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 24, 24), Point.Empty, new Size(24, 24),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = MinimumSizeRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "24x24 Button should not trigger");
    }

    [TestMethod]
    public void MinimumSize_Check_SmallContainer_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(10, 10, 10, 10), Point.Empty, new Size(10, 10),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = MinimumSizeRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "10x10 Panel should trigger MinimumSize (15px threshold)");
    }

    [TestMethod]
    public void MinimumSize_Check_Exact15x15_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = MinimumSizeRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "15x15 Panel should not trigger");
    }

    [TestMethod]
    public void MinimumSize_Check_ZeroSize_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 0, 0), Point.Empty, new Size(0, 0),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = MinimumSizeRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Zero-size control should not trigger");
    }

    [TestMethod]
    public void MinimumSize_Check_EmptyList_NoIssue()
    {
        var issues = MinimumSizeRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region TlpOverflowRule

    [TestMethod]
    public void TlpOverflowRule_ImplementsIRule()
    {
        var rule = new TlpOverflowRule();
        Assert.AreEqual("L008", rule.RuleId);
        Assert.AreEqual("TlpOverflow", rule.RuleName);
        Assert.AreEqual(Severity.Error, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void TlpOverflow_Check_HorizontalOverflow_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("tlp1", "TableLayoutPanel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(50, 0, 80, 30), Point.Empty, new Size(80, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp1", "TableLayoutPanel", 1)
        };

        var issues = TlpOverflowRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Button at X=50 with width=80 (right=130) should overflow TLP width=100");
        Assert.AreEqual("L008", issues[0].RuleId);
    }

    [TestMethod]
    public void TlpOverflow_Check_VerticalOverflow_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("tlp1", "TableLayoutPanel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(0, 50, 30, 80), Point.Empty, new Size(30, 80),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp1", "TableLayoutPanel", 1)
        };

        var issues = TlpOverflowRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Button at Y=50 with height=80 (bottom=130) should overflow TLP height=100");
    }

    [TestMethod]
    public void TlpOverflow_Check_FittingChild_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("tlp1", "TableLayoutPanel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(10, 10, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp1", "TableLayoutPanel", 1)
        };

        var issues = TlpOverflowRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Fitting child should not trigger");
    }

    [TestMethod]
    public void TlpOverflow_Check_NonTLP_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(50, 0, 80, 30), Point.Empty, new Size(80, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 1)
        };

        var issues = TlpOverflowRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Panel should not trigger TlpOverflow");
    }

    [TestMethod]
    public void TlpOverflow_Check_ZeroSizeChild_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("tlp1", "TableLayoutPanel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(50, 0, 0, 0), Point.Empty, new Size(0, 0),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp1", "TableLayoutPanel", 1)
        };

        var issues = TlpOverflowRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Zero-size child should not trigger");
    }

    [TestMethod]
    public void TlpOverflow_Check_EmptyList_NoIssue()
    {
        var issues = TlpOverflowRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region TlpAutoSizeConflictRule

    [TestMethod]
    public void TlpAutoSizeConflictRule_ImplementsIRule()
    {
        var rule = new TlpAutoSizeConflictRule();
        Assert.AreEqual("L009", rule.RuleId);
        Assert.AreEqual("TlpAutoSizeConflict", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void TlpAutoSizeConflict_Check_AutoSizeInTLP_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            new("tlp1", "TableLayoutPanel", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(0, 0, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp1", "TableLayoutPanel", 1)
        };

        var issues = TlpAutoSizeConflictRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "AutoSize Button in TLP should trigger TlpAutoSizeConflict");
        Assert.AreEqual("L009", issues[0].RuleId);
    }

    [TestMethod]
    public void TlpAutoSizeConflict_Check_NonAutoSizeInTLP_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("tlp1", "TableLayoutPanel", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(0, 0, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "tlp1", "TableLayoutPanel", 1)
        };

        var issues = TlpAutoSizeConflictRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Non-AutoSize Button in TLP should not trigger");
    }

    [TestMethod]
    public void TlpAutoSizeConflict_Check_NonTLP_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(0, 0, 50, 30), Point.Empty, new Size(50, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 1)
        };

        var issues = TlpAutoSizeConflictRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "AutoSize Button in Panel should not trigger");
    }

    [TestMethod]
    public void TlpAutoSizeConflict_Check_ZeroSize_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            new("tlp1", "TableLayoutPanel", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("btn1", "Button", new Rectangle(0, 0, 0, 0), Point.Empty, new Size(0, 0),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp1", "TableLayoutPanel", 1)
        };

        var issues = TlpAutoSizeConflictRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Zero-size AutoSize Button should not trigger");
    }

    [TestMethod]
    public void TlpAutoSizeConflict_Check_EmptyList_NoIssue()
    {
        var issues = TlpAutoSizeConflictRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion

    #region ControlCountLimitRule

    [TestMethod]
    public void ControlCountLimitRule_ImplementsIRule()
    {
        var rule = new ControlCountLimitRule();
        Assert.AreEqual("PERF001", rule.RuleId);
        Assert.AreEqual("ControlCountLimit", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void ControlCountLimit_Check_Over100_ReturnsIssue()
    {
        var controls = new List<ControlRect>();
        for (int i = 0; i < 101; i++)
        {
            controls.Add(new ControlRect(
                $"ctrl{i}", "Button", new Rectangle(i * 2, 0, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0));
        }

        var issues = ControlCountLimitRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "101 controls should trigger ControlCountLimit");
        Assert.AreEqual("PERF001", issues[0].RuleId);
        Assert.IsTrue(issues[0].Detail.Contains("101"));
    }

    [TestMethod]
    public void ControlCountLimit_Check_Exactly100_NoIssue()
    {
        var controls = new List<ControlRect>();
        for (int i = 0; i < 100; i++)
        {
            controls.Add(new ControlRect(
                $"ctrl{i}", "Button", new Rectangle(i * 2, 0, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0));
        }

        var issues = ControlCountLimitRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Exactly 100 controls should not trigger");
    }

    [TestMethod]
    public void ControlCountLimit_Check_EmptyList_NoIssue()
    {
        var issues = ControlCountLimitRule.Check(new List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    #endregion
}
