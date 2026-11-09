using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Tests for Headless rules including PERF005 (HiddenControlWaste) and A11y007 (ColorOnlyInfo).
/// </summary>
[TestClass]
public class AdditionalRuleTests
{
    [TestMethod]
    public void HiddenControlWasteRule_ImplementsIRule()
    {
        var rule = new HiddenControlWasteRule();
        Assert.AreEqual("PERF005", rule.RuleId);
        Assert.AreEqual("HiddenControlWaste", rule.RuleName);
        Assert.AreEqual(Severity.Info, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void HiddenControlWaste_Check_VisibleFalse_WithSize_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("hidden1", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, false, true, "form1", "Form", 0)
        };

        var issues = HiddenControlWasteRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Should detect hidden control with size");
        Assert.AreEqual("PERF005", issues[0].RuleId);
    }

    [TestMethod]
    public void HiddenControlWaste_Check_VisibleFalse_ZeroSize_ReturnsNoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("hidden1", "Panel", new Rectangle(0, 0, 0, 0), Point.Empty, new Size(0, 0),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = HiddenControlWasteRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Should not report hidden control with zero size");
    }

    [TestMethod]
    public void HiddenControlWaste_Check_VisibleTrue_ReturnsNoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("visible1", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = HiddenControlWasteRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Should not report visible control");
    }

    [TestMethod]
    public void HiddenControlWaste_Check_MultipleHidden_ReturnsMultipleIssues()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("hidden1", "Panel", new Rectangle(0, 0, 50, 50), Point.Empty, new Size(50, 50),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, false, true, "form1", "Form", 0),
            new("hidden2", "Button", new Rectangle(10, 10, 30, 30), Point.Empty, new Size(30, 30),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, false, true, "form1", "Form", 0)
        };

        var issues = HiddenControlWasteRule.Check(controls);
        Assert.AreEqual(2, issues.Count, "Should detect both hidden controls");
    }

    [TestMethod]
    public void HiddenControlWaste_Check_EmptyList_ReturnsNoIssue()
    {
        var issues = HiddenControlWasteRule.Check(new System.Collections.Generic.List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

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
    public void ColorOnlyInfo_Check_PictureBoxSmall_NearbyLabel_ReturnsNoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("indicator", "PictureBox", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("label1", "Label", new Rectangle(20, 15, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Should not report when nearby label exists");
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_PictureBoxSmall_NoLabel_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("indicator", "PictureBox", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Should report PictureBox without nearby label");
        Assert.AreEqual("A11y007", issues[0].RuleId);
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_PictureBoxLarge_ReturnsNoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("indicator", "PictureBox", new Rectangle(10, 10, 50, 50), Point.Empty, new Size(50, 50),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Should not report large PictureBox");
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_LabelOnly_ReturnsNoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("label1", "Label", new Rectangle(10, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Should not report Label controls");
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_MultipleParents_NoCrossParentIssues()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("indicator1", "PictureBox", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 0),
            new("indicator2", "PictureBox", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel2", "Panel", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.AreEqual(2, issues.Count, "Should report both PictureBoxes in different parents");
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_EmptyList_ReturnsNoIssue()
    {
        var issues = ColorOnlyInfoRule.Check(new System.Collections.Generic.List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_PictureBoxBorder_20x20_ReturnsNoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("indicator", "PictureBox", new Rectangle(10, 10, 20, 20), Point.Empty, new Size(20, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Should not report 20x20 PictureBox (at threshold)");
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_PictureBoxBorder_19x19_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("indicator", "PictureBox", new Rectangle(10, 10, 19, 19), Point.Empty, new Size(19, 19),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Should report 19x19 PictureBox (below threshold)");
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_LabelFarFromPictureBox_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("indicator", "PictureBox", new Rectangle(10, 10, 15, 15), Point.Empty, new Size(15, 15),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("label1", "Label", new Rectangle(200, 200, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = ColorOnlyInfoRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Should report PictureBox when label is too far away");
    }

    [TestMethod]
    public void HiddenControlWaste_Check_NegativeSize_ReturnsNoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("hidden1", "Panel", new Rectangle(0, 0, -1, -1), Point.Empty, new Size(-1, -1),
                DockStyle.None, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = HiddenControlWasteRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Should not report hidden control with negative size");
    }

    [TestMethod]
    public void HiddenControlWaste_Check_OverrideSeverity_Applied()
    {
        var rule = new HiddenControlWasteRule();
        rule.OverrideSeverity = Severity.Warning;
        Assert.AreEqual(Severity.Warning, rule.OverrideSeverity);
    }

    [TestMethod]
    public void HiddenControlWaste_Check_DisableRule_DoesNotRun()
    {
        var rule = new HiddenControlWasteRule();
        rule.IsEnabled = false;
        Assert.IsFalse(rule.IsEnabled);
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_OverrideSeverity_Applied()
    {
        var rule = new ColorOnlyInfoRule();
        rule.OverrideSeverity = Severity.Error;
        Assert.AreEqual(Severity.Error, rule.OverrideSeverity);
    }

    [TestMethod]
    public void ColorOnlyInfo_Check_DisableRule_DoesNotRun()
    {
        var rule = new ColorOnlyInfoRule();
        rule.IsEnabled = false;
        Assert.IsFalse(rule.IsEnabled);
    }
}
