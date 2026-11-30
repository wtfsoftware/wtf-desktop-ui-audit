using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Wtf.DesktopUiAudit.Rules;
using Wtf.DesktopUiAudit.Headless.Rules;
using Wtf.DesktopUiAudit.Tests.TestFixture;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Tests for TabOrderAlignmentRule, TlpDockConflictRule, MissingFormLabelRule, and expanded LayoutExtensions.
/// </summary>
[TestClass]
public class MoreHeadlessRuleTests
{
    [TestMethod]
    public void TabOrderAlignmentRule_ImplementsIRule()
    {
        var rule = new TabOrderAlignmentRule();
        Assert.AreEqual("A11y001", rule.RuleId);
        Assert.AreEqual("TabOrderAlignment", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
        Assert.IsTrue(rule.IsEnabled);
    }

    [TestMethod]
    public void TabOrderAlignment_Check_FewerThan2Interactive_ReturnsNoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("button1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = TabOrderAlignmentRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void TabOrderAlignment_Check_SameRowRightToLeft_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("button1", "Button", new Rectangle(100, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabIndex: 0),
            new("button2", "Button", new Rectangle(10, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabIndex: 1)
        };

        var issues = TabOrderAlignmentRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "button1 (TabIndex 0) at X=100 is visually after button2 (TabIndex 1) at X=10");
    }

    [TestMethod]
    public void TabOrderAlignment_Check_SameRowLeftToRight_ReturnsNoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("button1", "Button", new Rectangle(10, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabIndex: 0),
            new("button2", "Button", new Rectangle(70, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabIndex: 1)
        };

        var issues = TabOrderAlignmentRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void TabOrderAlignment_Check_TopToBottom_ReturnsNoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("button1", "Button", new Rectangle(10, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabIndex: 0),
            new("button2", "Button", new Rectangle(10, 40, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabIndex: 1)
        };

        var issues = TabOrderAlignmentRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void TabOrderAlignment_Check_BottomToTop_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("button1", "Button", new Rectangle(10, 50, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabIndex: 0),
            new("button2", "Button", new Rectangle(10, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabIndex: 1)
        };

        var issues = TabOrderAlignmentRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void TabOrderAlignment_Check_UnknownTabIndex_Silent()
    {
        // Array order would look out of order; without real TabIndex data the rule must not guess.
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("button1", "Button", new Rectangle(100, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("button2", "Button", new Rectangle(10, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = TabOrderAlignmentRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void TabOrderAlignment_Check_NonTabStopSkipped()
    {
        // button1 (TabStop=false) is skipped by the runtime tab walk: remaining order matches visual.
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("button1", "Button", new Rectangle(100, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabStop: false, tabIndex: 0),
            new("button2", "Button", new Rectangle(10, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabIndex: 1),
            new("button3", "Button", new Rectangle(70, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0, tabIndex: 2)
        };

        var issues = TabOrderAlignmentRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void TabOrderAlignment_Check_NonInteractiveIgnored()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("label1", "Label", new Rectangle(10, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("label2", "Label", new Rectangle(70, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };

        var issues = TabOrderAlignmentRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void TabOrderAlignment_Check_DifferentParents_NoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("button1", "Button", new Rectangle(100, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 1),
            new("button2", "Button", new Rectangle(10, 10, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel2", "Panel", 1)
        };

        var issues = TabOrderAlignmentRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void TlpDockConflictRule_ImplementsIRule()
    {
        var rule = new TlpDockConflictRule();
        Assert.AreEqual("L010", rule.RuleId);
        Assert.AreEqual("TlpDockConflict", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
    }

    [TestMethod]
    public void TlpDockConflict_Check_FillAndSideInTLP_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("tlp", "TableLayoutPanel", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("button1", "Button", new Rectangle(0, 0, 50, 50), Point.Empty, new Size(50, 50),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp", "TableLayoutPanel", 1),
            new("button2", "Button", new Rectangle(0, 0, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.Top, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp", "TableLayoutPanel", 1)
        };

        var issues = TlpDockConflictRule.Check(controls);
        Assert.IsTrue(issues.Count > 0, "Fill + Top dock conflict in TableLayoutPanel");
        Assert.AreEqual("L010", issues[0].RuleId);
    }

    [TestMethod]
    public void TlpDockConflict_Check_FillAndFill_NoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("tlp", "TableLayoutPanel", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("button1", "Button", new Rectangle(0, 0, 50, 50), Point.Empty, new Size(50, 50),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp", "TableLayoutPanel", 1),
            new("button2", "Button", new Rectangle(0, 0, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp", "TableLayoutPanel", 1)
        };

        var issues = TlpDockConflictRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void TlpDockConflict_Check_NonTLP_NoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("button1", "Button", new Rectangle(0, 0, 50, 50), Point.Empty, new Size(50, 50),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 1),
            new("button2", "Button", new Rectangle(0, 0, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.Top, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "panel1", "Panel", 1)
        };

        var issues = TlpDockConflictRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Only TableLayoutPanel triggers this rule");
    }

    [TestMethod]
    public void TlpDockConflict_Check_SingleDockControl_NoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("tlp", "TableLayoutPanel", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("button1", "Button", new Rectangle(0, 0, 50, 50), Point.Empty, new Size(50, 50),
                DockStyle.Fill, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp", "TableLayoutPanel", 1)
        };

        var issues = TlpDockConflictRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void TlpDockConflict_Check_NoneDock_NoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("tlp", "TableLayoutPanel", new Rectangle(0, 0, 200, 200), Point.Empty, new Size(200, 200),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("button1", "Button", new Rectangle(0, 0, 50, 50), Point.Empty, new Size(50, 50),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp", "TableLayoutPanel", 1),
            new("button2", "Button", new Rectangle(55, 0, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "tlp", "TableLayoutPanel", 1)
        };

        var issues = TlpDockConflictRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void MissingFormLabelRule_ImplementsIRule()
    {
        var rule = new MissingFormLabelRule();
        Assert.AreEqual("A11y008", rule.RuleId);
        Assert.AreEqual("MissingFormLabel", rule.RuleName);
        Assert.AreEqual(Severity.Warning, rule.DefaultSeverity);
    }

    [TestMethod]
    public void MissingFormLabel_Check_PanelNoAccessibleName_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void MissingFormLabel_Check_PanelWithAccessibleName_NoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0,
                accessibleName: "My Panel")
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void MissingFormLabel_Check_PanelWithText_NoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0,
                text: "Panel Label")
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void MissingFormLabel_Check_EmptyName_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void MissingFormLabel_Check_UGooupWithAccessibleName_NoIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("group1", "GroupBox", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0,
                accessibleName: "Settings Group")
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void MissingFormLabel_Check_UserControlNoLabel_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("userControl1", "UserControl", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void MissingFormLabel_Check_FlowLayoutPanelNoLabel_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("flow1", "FlowLayoutPanel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void MissingFormLabel_Check_TableLayoutPanelNoLabel_ReturnsIssue()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("table1", "TableLayoutPanel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.IsTrue(issues.Count > 0);
    }

    [TestMethod]
    public void MissingFormLabel_Check_SeparatorName_Excluded()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("separator1", "Panel", new Rectangle(0, 0, 100, 5), Point.Empty, new Size(100, 5),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Controls starting with 'separator' should be excluded");
    }

    [TestMethod]
    public void MissingFormLabel_Check_LineName_Excluded()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("linePanel", "Panel", new Rectangle(0, 0, 100, 5), Point.Empty, new Size(100, 5),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Controls starting with 'line' should be excluded");
    }

    [TestMethod]
    public void MissingFormLabel_Check_PrivateName_Excluded()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("_privatePanel", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Controls starting with '_' should be excluded");
    }

    [TestMethod]
    public void MissingFormLabel_Check_LabelType_Excluded()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("label1", "Label", new Rectangle(0, 0, 50, 20), Point.Empty, new Size(50, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.AreEqual(0, issues.Count, "Label is not a container type");
    }

    [TestMethod]
    public void MissingFormLabel_Check_EmptyControls_ReturnsEmpty()
    {
        var issues = MissingFormLabelRule.Check(new System.Collections.Generic.List<ControlRect>());
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void MissingFormLabel_Check_MultipleContainers_MultipleIssues()
    {
        var controls = new System.Collections.Generic.List<ControlRect>
        {
            new("panel1", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0),
            new("panel2", "Panel", new Rectangle(0, 0, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, null, null, 0)
        };

        var issues = MissingFormLabelRule.Check(controls);
        Assert.AreEqual(2, issues.Count);
    }

    // LayoutExtensions additional tests
    // Layout baseline tests removed - require UI and cannot run headlessly

    [TestMethod]
    public void PassLayoutWithoutErrors_GoodForm_Passes()
    {
        var form = new GoodForm();
        form.CreateControl();

        var report = form.PassLayoutWithoutErrors();
        Assert.IsNotNull(report);
        Assert.AreEqual(0, report.ErrorCount);
    }

    [TestMethod]
    public void PassLayoutWithoutErrors_BrokenForm_Throws()
    {
        var form = new BrokenFormForTests();
        form.CreateControl();

        Assert.ThrowsException<LayoutAssertException>(() => form.PassLayoutWithoutErrors());
    }

    [TestMethod]
    public void CheckLayoutWith_BrokenForm_WithCustomRules_ReturnsReport()
    {
        var form = new BrokenFormForTests();
        form.CreateControl();

        var report = form.CheckLayoutWith(registry =>
        {
            registry.IncludeOnly("L001");
        });

        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void GetLayoutReport_GoodForm_ReturnsReport()
    {
        var report = LayoutExtensions.GetLayoutReport<GoodForm>();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void GetLayoutReport_BrokenForm_ReturnsReport()
    {
        var report = LayoutExtensions.GetLayoutReport<BrokenFormForTests>();
        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckLayout_WithFormInstance_ReturnsReport()
    {
        var form = new GoodForm();
        form.CreateControl();

        var report = form.CheckLayout();
        Assert.IsNotNull(report);
        Assert.IsNotNull(report.Issues);
    }
}
