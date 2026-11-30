using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Wtf.DesktopUiAudit.Headless.Rules;
using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Tests for the UX convention rules UX001-UX009 (plus the FormInfo plumbing
/// they rely on: context extension copy in Execute(context, ruleIds)).
/// </summary>
[TestClass]
public class UxRulesTests
{
    private static ControlRect C(
        string name, string type, int x, int y, int w, int h,
        string parent = "form1", string? text = null, int tabIndex = -1, bool tabStop = true,
        bool enabled = true, bool visible = true, string? font = null, float fontSize = 0f,
        string? accessibleName = null, DockStyle dock = DockStyle.None)
        => new(name, type, new Rectangle(x, y, w, h), new Point(x, y), new Size(w, h),
            dock, AnchorStyles.None, false, Padding.Empty, 0, 0, 0, 0,
            visible, enabled, parent, "Form", 0,
            text: text, fontSize: fontSize, accessibleName: accessibleName,
            tabStop: tabStop, tabIndex: tabIndex, fontFamily: font);

    private static FormInfo Dialog(Size? client = null, string? accept = null, string? cancel = null)
        => new(FormBorderStyle.FixedDialog, accept, cancel, false, false, client ?? new Size(400, 300));

    // ---------- UX001 TabIndexDuplicates ----------

    [TestMethod]
    public void Ux001_DuplicateTabIndex_SameParent_Reports()
    {
        var controls = new List<ControlRect>
        {
            C("btnA", "Button", 10, 10, 80, 24, tabIndex: 1),
            C("btnB", "Button", 100, 10, 80, 24, tabIndex: 1),
        };
        var issues = TabIndexDuplicatesRule.Check(controls);
        Assert.AreEqual(1, issues.Count);
        StringAssert.Contains(issues[0].Detail, "btnA, btnB");
        StringAssert.Contains(issues[0].Detail, "TabIndex 1");
    }

    [TestMethod]
    public void Ux001_UniqueOrUnknownTabIndex_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnA", "Button", 10, 10, 80, 24, tabIndex: 0),
            C("btnB", "Button", 100, 10, 80, 24, tabIndex: 1),
            C("btnC", "Button", 200, 10, 80, 24), // tabIndex -1
            C("btnD", "Button", 300, 10, 80, 24), // tabIndex -1
        };
        Assert.AreEqual(0, TabIndexDuplicatesRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux001_DifferentParents_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnA", "Button", 10, 10, 80, 24, parent: "panel1", tabIndex: 1),
            C("btnB", "Button", 10, 10, 80, 24, parent: "panel2", tabIndex: 1),
        };
        Assert.AreEqual(0, TabIndexDuplicatesRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux001_NonTabbableExcluded()
    {
        var controls = new List<ControlRect>
        {
            C("btnA", "Button", 10, 10, 80, 24, tabIndex: 1, tabStop: false),
            C("btnB", "Button", 100, 10, 80, 24, tabIndex: 1),
        };
        Assert.AreEqual(0, TabIndexDuplicatesRule.Check(controls).Count);
    }

    // ---------- UX002 MnemonicDuplicates ----------

    [TestMethod]
    public void Ux002_SameLetter_SameContainer_Reports()
    {
        var controls = new List<ControlRect>
        {
            C("btnSave", "Button", 10, 10, 80, 24, text: "&Save"),
            C("chkShow", "CheckBox", 10, 40, 80, 24, text: "&Show"),
        };
        var issues = MnemonicDuplicatesRule.Check(controls);
        Assert.AreEqual(1, issues.Count);
        StringAssert.Contains(issues[0].Detail, "Alt+S");
    }

    [TestMethod]
    public void Ux002_DifferentParents_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnSave", "Button", 10, 10, 80, 24, parent: "panel1", text: "&Save"),
            C("btnSort", "Button", 10, 10, 80, 24, parent: "panel2", text: "&Sort"),
        };
        Assert.AreEqual(0, MnemonicDuplicatesRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux002_EscapedAmpersand_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnA", "Button", 10, 10, 80, 24, text: "Tom && Jerry"),
            C("btnB", "Button", 10, 40, 80, 24, text: "Salt && Pepper"),
        };
        Assert.AreEqual(0, MnemonicDuplicatesRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux002_TextBoxAmpersandIsLiteral_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("txtA", "TextBox", 10, 10, 80, 24, text: "&save"),
            C("txtB", "TextBox", 10, 40, 80, 24, text: "&sort"),
        };
        Assert.AreEqual(0, MnemonicDuplicatesRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux002_TrailingAmpersand_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnA", "Button", 10, 10, 80, 24, text: "Save&"),
            C("btnB", "Button", 10, 40, 80, 24, text: "Sort&"),
        };
        Assert.AreEqual(0, MnemonicDuplicatesRule.Check(controls).Count);
    }

    // ---------- UX003 InteractiveTabStopOff ----------

    [TestMethod]
    public void Ux003_VisibleEnabledInputNoTabStop_Reports()
    {
        var controls = new List<ControlRect>
        {
            C("txtName", "TextBox", 10, 10, 120, 24, tabStop: false),
        };
        var issues = InteractiveTabStopOffRule.Check(controls);
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("UX003", issues[0].RuleId);
    }

    [TestMethod]
    public void Ux003_PictureBoxDefaultNoTabStop_Silent()
    {
        // PictureBox/ProgressBar default TabStop=false; that is correct, not a finding.
        var controls = new List<ControlRect>
        {
            C("picLogo", "PictureBox", 10, 10, 64, 64, tabStop: false),
            C("pbBusy", "ProgressBar", 10, 80, 120, 16, tabStop: false),
        };
        Assert.AreEqual(0, InteractiveTabStopOffRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux003_DisabledOrHidden_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("txtA", "TextBox", 10, 10, 120, 24, tabStop: false, enabled: false),
            C("txtB", "TextBox", 10, 40, 120, 24, tabStop: false, visible: false),
        };
        Assert.AreEqual(0, InteractiveTabStopOffRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux003_TabStopOn_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("txtName", "TextBox", 10, 10, 120, 24),
        };
        Assert.AreEqual(0, InteractiveTabStopOffRule.Check(controls).Count);
    }

    // ---------- UX004 DialogDefaultButtons ----------

    [TestMethod]
    public void Ux004_AcceptTextWithoutAcceptButton_Reports()
    {
        var controls = new List<ControlRect>
        {
            C("btnOk", "Button", 10, 250, 80, 26, text: "OK"),
            C("btnCancel", "Button", 100, 250, 80, 26, text: "Cancel"),
        };
        var issues = DialogDefaultButtonsRule.Check(controls, Dialog());
        Assert.AreEqual(2, issues.Count);
        CollectionAssert.AreEquivalent(
            new[] { "btnOk", "btnCancel" }, issues.Select(i => i.ControlName).ToArray());
    }

    [TestMethod]
    public void Ux004_ButtonsAssigned_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnOk", "Button", 10, 250, 80, 26, text: "&OK"),
            C("btnCancel", "Button", 100, 250, 80, 26, text: "Cancel"),
        };
        var issues = DialogDefaultButtonsRule.Check(controls, Dialog(accept: "btnOk", cancel: "btnCancel"));
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Ux004_NoFormInfo_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnOk", "Button", 10, 250, 80, 26, text: "OK"),
        };
        Assert.AreEqual(0, DialogDefaultButtonsRule.Check(controls, null).Count);
    }

    [TestMethod]
    public void Ux004_NoDialogWords_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnRefresh", "Button", 10, 10, 80, 26, text: "Refresh"),
        };
        Assert.AreEqual(0, DialogDefaultButtonsRule.Check(controls, Dialog()).Count);
    }

    // ---------- UX005 DialogButtonPlacement ----------

    private static List<ControlRect> OkCancelButtons(Rectangle ok, Rectangle cancel) => new()
    {
        C("btnOk", "Button", ok.X, ok.Y, ok.Width, ok.Height, text: "OK"),
        C("btnCancel", "Button", cancel.X, cancel.Y, cancel.Width, cancel.Height, text: "Cancel"),
    };

    [TestMethod]
    public void Ux005_ConventionalLayout_Silent()
    {
        // 400x300 dialog: bottom band starts at 220, right edge zone at >= 340.
        var controls = OkCancelButtons(new Rectangle(220, 250, 80, 26), new Rectangle(310, 250, 80, 26));
        Assert.AreEqual(0, DialogButtonPlacementRule.Check(controls, Dialog()).Count);
    }

    [TestMethod]
    public void Ux005_CancelLeftOfOk_Reports()
    {
        var controls = OkCancelButtons(new Rectangle(310, 250, 80, 26), new Rectangle(220, 250, 80, 26));
        var issues = DialogButtonPlacementRule.Check(controls, Dialog());
        Assert.IsTrue(issues.Any(i => i.Detail!.Contains("accept button to the left")));
    }

    [TestMethod]
    public void Ux005_NotInBottomBand_Reports()
    {
        var controls = OkCancelButtons(new Rectangle(100, 40, 80, 26), new Rectangle(190, 40, 80, 26));
        var issues = DialogButtonPlacementRule.Check(controls, Dialog());
        Assert.AreEqual(2, issues.Count(i => i.Detail!.Contains("bottom band")));
    }

    [TestMethod]
    public void Ux005_NotRightAligned_Reports()
    {
        var controls = OkCancelButtons(new Rectangle(20, 250, 80, 26), new Rectangle(110, 250, 80, 26));
        var issues = DialogButtonPlacementRule.Check(controls, Dialog());
        Assert.IsTrue(issues.Any(i => i.Detail!.Contains("right edge")));
    }

    [TestMethod]
    public void Ux005_ResizableForm_Silent()
    {
        var controls = OkCancelButtons(new Rectangle(20, 40, 80, 26), new Rectangle(110, 40, 80, 26));
        var info = new FormInfo(FormBorderStyle.Sizable, null, null, true, true, new Size(400, 300));
        Assert.AreEqual(0, DialogButtonPlacementRule.Check(controls, info).Count);
    }

    [TestMethod]
    public void Ux005_ManyButtons_Silent()
    {
        var controls = OkCancelButtons(new Rectangle(20, 40, 60, 26), new Rectangle(90, 40, 60, 26));
        for (int i = 0; i < 5; i++)
            controls.Add(C($"btnTool{i}", "Button", 10 + i * 65, 100, 60, 26, text: $"Tool {i}"));
        Assert.AreEqual(0, DialogButtonPlacementRule.Check(controls, Dialog()).Count);
    }

    // ---------- UX006 FontFamilyMixing ----------

    [TestMethod]
    public void Ux006_MinorityFamily_Reports()
    {
        var controls = new List<ControlRect>
        {
            C("txtA", "TextBox", 10, 10, 100, 24, font: "Segoe UI"),
            C("txtB", "TextBox", 10, 40, 100, 24, font: "Segoe UI"),
            C("txtC", "TextBox", 10, 70, 100, 24, font: "Arial"),
        };
        var issues = FontFamilyMixingRule.Check(controls);
        Assert.AreEqual(1, issues.Count);
        StringAssert.Contains(issues[0].Detail, "Arial");
        StringAssert.Contains(issues[0].Detail, "Segoe UI");
    }

    [TestMethod]
    public void Ux006_UniformOrUnknown_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("txtA", "TextBox", 10, 10, 100, 24, font: "Segoe UI"),
            C("txtB", "TextBox", 10, 40, 100, 24, font: "Segoe UI"),
            C("txtC", "TextBox", 10, 70, 100, 24), // unknown family
            C("btnA", "Button", 10, 100, 100, 24, font: "Arial"), // different type: fine
        };
        Assert.AreEqual(0, FontFamilyMixingRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux006_DifferentParents_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("txtA", "TextBox", 10, 10, 100, 24, parent: "panel1", font: "Segoe UI"),
            C("txtB", "TextBox", 10, 10, 100, 24, parent: "panel2", font: "Arial"),
        };
        Assert.AreEqual(0, FontFamilyMixingRule.Check(controls).Count);
    }

    // ---------- UX007 FontSizeOutlier ----------

    [TestMethod]
    public void Ux007_OutlierInteractive_Reports()
    {
        var controls = new List<ControlRect>
        {
            C("btnA", "Button", 10, 10, 80, 24, fontSize: 9f),
            C("btnB", "Button", 10, 40, 80, 24, fontSize: 9f),
            C("btnC", "Button", 10, 70, 80, 24, fontSize: 9f),
            C("btnYell", "Button", 10, 100, 80, 24, fontSize: 14f),
        };
        var issues = FontSizeOutlierRule.Check(controls);
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("btnYell", issues[0].ControlName);
        Assert.AreEqual(Severity.Info, issues[0].Severity);
    }

    [TestMethod]
    public void Ux007_WithinOnePoint_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnA", "Button", 10, 10, 80, 24, fontSize: 9f),
            C("btnB", "Button", 10, 40, 80, 24, fontSize: 9f),
            C("btnC", "Button", 10, 70, 80, 24, fontSize: 9f),
            C("btnD", "Button", 10, 100, 80, 24, fontSize: 9.8f), // <= 1 pt away
        };
        Assert.AreEqual(0, FontSizeOutlierRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux007_ModalTie_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnA", "Button", 10, 10, 80, 24, fontSize: 9f),
            C("btnB", "Button", 10, 40, 80, 24, fontSize: 9f),
            C("btnC", "Button", 10, 70, 80, 24, fontSize: 12f),
            C("btnD", "Button", 10, 100, 80, 24, fontSize: 12f),
        };
        Assert.AreEqual(0, FontSizeOutlierRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux007_TwoSiblings_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("btnA", "Button", 10, 10, 80, 24, fontSize: 9f),
            C("btnB", "Button", 10, 40, 80, 24, fontSize: 14f),
        };
        Assert.AreEqual(0, FontSizeOutlierRule.Check(controls).Count);
    }

    // ---------- UX008 EmptyGroupBox ----------

    [TestMethod]
    public void Ux008_EmptyGroupBox_Reports()
    {
        var controls = new List<ControlRect>
        {
            C("grpOld", "GroupBox", 10, 10, 120, 100),
        };
        var issues = EmptyGroupBoxRule.Check(controls);
        Assert.AreEqual(1, issues.Count);
    }

    [TestMethod]
    public void Ux008_HasChild_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("grpBox", "GroupBox", 10, 10, 120, 100),
            C("btnIn", "Button", 20, 30, 80, 24, parent: "grpBox"),
        };
        Assert.AreEqual(0, EmptyGroupBoxRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux008_DockedOrSmall_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("grpDock", "GroupBox", 0, 0, 400, 100, dock: DockStyle.Top),
            C("grpTiny", "GroupBox", 10, 10, 40, 40),
        };
        Assert.AreEqual(0, EmptyGroupBoxRule.Check(controls).Count);
    }

    // ---------- UX009 LabelFarFromInput ----------

    [TestMethod]
    public void Ux009_NearbyLabel_Silent()
    {
        var controls = new List<ControlRect>
        {
            C("lblName", "Label", 10, 12, 60, 20, text: "Name:"),
            C("txtName", "TextBox", 75, 10, 120, 24),
        };
        Assert.AreEqual(0, LabelFarFromInputRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux009_LabelFar_Reports()
    {
        var controls = new List<ControlRect>
        {
            C("lblName", "Label", 10, 12, 60, 20, text: "Name:"),
            C("txtName", "TextBox", 220, 10, 120, 24), // gap 150 px
        };
        var issues = LabelFarFromInputRule.Check(controls);
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("txtName", issues[0].ControlName);
    }

    [TestMethod]
    public void Ux009_LabelAboveClose_Silent()
    {
        // Directly above the input: horizontal spans overlap, vertical gap 4 px.
        var controls = new List<ControlRect>
        {
            C("lblName", "Label", 300, 10, 60, 20, text: "Name:"),
            C("txtName", "TextBox", 300, 34, 120, 24),
        };
        Assert.AreEqual(0, LabelFarFromInputRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux009_AccessibleNameExempt()
    {
        var controls = new List<ControlRect>
        {
            C("lblOther", "Label", 10, 12, 60, 20, text: "Other:"),
            C("txtName", "TextBox", 220, 10, 120, 24, accessibleName: "Full name"),
        };
        Assert.AreEqual(0, LabelFarFromInputRule.Check(controls).Count);
    }

    [TestMethod]
    public void Ux009_NoLabelSameParent_Silent()
    {
        // A11y005 MissingLabel owns the "no label at all" case.
        var controls = new List<ControlRect>
        {
            C("txtName", "TextBox", 220, 10, 120, 24),
        };
        Assert.AreEqual(0, LabelFarFromInputRule.Check(controls).Count);
    }

    // ---------- plumbing ----------

    [TestMethod]
    public void ExecuteByRuleIds_CarriesFormInfoExtension()
    {
        var registry = new RuleRegistry();
        registry.Register<DialogDefaultButtonsRule>();
        var controls = new List<ControlRect>
        {
            C("btnOk", "Button", 10, 250, 80, 26, text: "OK"),
        };
        var context = new RuleContext(controls, new Size(400, 300));
        context.SetExtension("formInfo", Dialog());

        var issues = registry.Execute(context, new[] { "UX004" });
        Assert.AreEqual(1, issues.Count);
    }

    [TestMethod]
    public void UxProfile_EnablesUxAndA11yDisablesPerf()
    {
        var registry = new RuleRegistry()
            .Register<TabIndexDuplicatesRule>()
            .Register<TabOrderAlignmentRule>()
            .Register<NoOverlapsRule>()
            .Register<ControlCountLimitRule>();
        registry.ApplyProfile(RuleProfile.Ux);

        Assert.IsTrue(registry.All.Single(r => r.RuleId == "UX001").IsEnabled);
        Assert.IsTrue(registry.All.Single(r => r.RuleId == "A11y001").IsEnabled);
        Assert.IsTrue(registry.All.Single(r => r.RuleId == "L001").IsEnabled);
        Assert.IsFalse(registry.All.Single(r => r.RuleId == "PERF001").IsEnabled);
    }

    [TestMethod]
    public void AccessibilityProfile_ExcludesUx()
    {
        var registry = new RuleRegistry()
            .Register<TabIndexDuplicatesRule>()
            .Register<TabOrderAlignmentRule>();
        registry.ApplyProfile(RuleProfile.Accessibility);
        Assert.IsFalse(registry.All.Single(r => r.RuleId == "UX001").IsEnabled);
    }

    [TestMethod]
    public void Check_DialogWithoutAcceptButton_ReportsUx004_EndToEnd()
    {
        // Proves LayoutChecker builds formInfo and UX rules read it through the context.
        var report = LayoutChecker.Check(new UxDialogForm());
        Assert.IsTrue(report.Issues.Any(i => i.RuleId == "UX004"),
            "UX004 must fire on a dialog with OK/Cancel and no AcceptButton/CancelButton set");
        Assert.IsFalse(report.Issues.Any(i => i.RuleId == "UX005"),
            "conventional placement must not trip UX005");
    }

    private sealed class UxDialogForm : Form
    {
        public UxDialogForm()
        {
            FormBorderStyle = FormBorderStyle.FixedDialog;
            ClientSize = new Size(400, 300);
            Controls.Add(new Button { Name = "btnOk", Text = "OK", Left = 220, Top = 250, Width = 80, Height = 26 });
            Controls.Add(new Button { Name = "btnCancel", Text = "Cancel", Left = 310, Top = 250, Width = 80, Height = 26 });
        }
    }
}
