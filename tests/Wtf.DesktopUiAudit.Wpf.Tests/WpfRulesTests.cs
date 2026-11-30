using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.Windows.Forms;
using Wtf.DesktopUiAudit.Headless.WpfRules;
using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Wpf.Tests;

[TestClass]
public class WpfRulesTests
{
    private ControlRect CreateControl(string name, string type, Rectangle bounds, Point location,
        Size size, string parentName, string parentType)
    {
        return new ControlRect(name, type, bounds, location, size,
            DockStyle.None, AnchorStyles.None, false,
            new Padding(0), 0, 0, 0, 0,
            true, true, parentName, parentType, 0,
            text: name);
    }

    [TestMethod]
    public void AlignmentConflictRule_Check_GridConflict_ReturnsIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("Btn1", "Button", new Rectangle(10, 10, 60, 25),
                new Point(10, 10), new Size(60, 25), "MyGrid", "Grid"),
            CreateControl("Btn2", "Button", new Rectangle(15, 12, 50, 20),
                new Point(15, 12), new Size(50, 20), "MyGrid", "Grid")
        };

        var issues = AlignmentConflictRule.Check(controls);

        Assert.IsTrue(issues.Count > 0, "Should detect Grid alignment conflict");
        Assert.AreEqual("WPF001", issues[0].RuleId);
    }

    [TestMethod]
    public void MarginOverflowRule_Check_ExcessiveLeftMargin_ReturnsWarning()
    {
        var controls = new List<ControlRect>
        {
            new("Lbl1", "Label", new Rectangle(60, 0, 50, 20),
                new Point(60, 0), new Size(50, 20),
                DockStyle.None, AnchorStyles.None, false,
                new Padding(60, 0, 0, 0), 60, 0, 0, 0,
                true, true, "Form1", "Form", 0, text: "Lbl1")
        };
        var formSize = new Size(300, 200);

        var issues = MarginOverflowRule.Check(controls, formSize);

        Assert.IsTrue(issues.Count > 0, "Should detect excessive left margin");
        Assert.AreEqual("WPF002", issues[0].RuleId);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
    }

    [TestMethod]
    public void MarginOverflowRule_Check_ExceedsRightBoundary_ReturnsError()
    {
        var controls = new List<ControlRect>
        {
            new("Panel1", "Panel", new Rectangle(200, 0, 120, 50),
                new Point(200, 0), new Size(120, 50),
                DockStyle.None, AnchorStyles.None, false,
                new Padding(0), 0, 0, 0, 0,
                true, true, "Form1", "Form", 0, text: "Panel1")
        };
        var formSize = new Size(300, 200);

        var issues = MarginOverflowRule.Check(controls, formSize);

        Assert.IsTrue(issues.Any(i => i.RuleId == "WPF002" && i.Severity == Severity.Error),
            "Should detect control exceeding form boundary");
    }

    [TestMethod]
    public void CanvasDetachmentRule_Check_MultipleAtOrigin_ReturnsError()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("Rect1", "Rectangle", new Rectangle(0, 0, 50, 50),
                new Point(0, 0), new Size(50, 50), "MyCanvas", "Canvas"),
            CreateControl("Rect2", "Rectangle", new Rectangle(0, 0, 40, 40),
                new Point(0, 0), new Size(40, 40), "MyCanvas", "Canvas")
        };

        var issues = CanvasDetachmentRule.Check(controls);

        Assert.IsTrue(issues.Count > 0, "Should detect multiple Canvas children at origin");
        Assert.AreEqual("WPF003", issues[0].RuleId);
        Assert.AreEqual(Severity.Error, issues[0].Severity);
    }

    [TestMethod]
    public void CanvasDetachmentRule_Check_SingleChild_ReturnsNoIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("Rect1", "Rectangle", new Rectangle(10, 10, 50, 50),
                new Point(10, 10), new Size(50, 50), "MyCanvas", "Canvas")
        };

        var issues = CanvasDetachmentRule.Check(controls);

        Assert.AreEqual(0, issues.Count, "Single Canvas child should not trigger issue");
    }

    [TestMethod]
    public void AlignmentConflictRule_Check_NonGridParent_ReturnsNoIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("Btn1", "Button", new Rectangle(10, 10, 60, 25),
                new Point(10, 10), new Size(60, 25), "FlowLayoutPanel1", "FlowLayoutPanel")
        };

        var issues = AlignmentConflictRule.Check(controls);

        Assert.AreEqual(0, issues.Count, "Non-Grid parent should not trigger conflict");
    }

    [TestMethod]
    public void MarginOverflowRule_Check_NormalMargins_ReturnsNoIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("Btn1", "Button", new Rectangle(10, 10, 60, 25),
                new Point(10, 10), new Size(60, 25), "Form1", "Form")
        };
        var formSize = new Size(400, 300);

        var issues = MarginOverflowRule.Check(controls, formSize);

        Assert.AreEqual(0, issues.Count, "Normal margins should not trigger issues");
    }

    // --- WPF004: ControlOverlap ---

    [TestMethod]
    public void ControlOverlapRule_Check_OverlappingButtons_ReturnsError()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("SaveBtn", "Button", new Rectangle(10, 10, 100, 30),
                new Point(10, 10), new Size(100, 30), "MainGrid", "Grid"),
            CreateControl("CloseBtn", "Button", new Rectangle(90, 15, 40, 20),
                new Point(90, 15), new Size(40, 20), "MainGrid", "Grid")
        };

        var issues = ControlOverlapRule.Check(controls);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("WPF004", issues[0].RuleId);
        Assert.AreEqual(Severity.Error, issues[0].Severity);
    }

    [TestMethod]
    public void ControlOverlapRule_Check_AdjacentOrNonInteractive_ReturnsNoIssue()
    {
        var controls = new List<ControlRect>
        {
            // edge-to-edge: no intersection
            CreateControl("Btn1", "Button", new Rectangle(0, 0, 100, 30),
                new Point(0, 0), new Size(100, 30), "MainGrid", "Grid"),
            CreateControl("Btn2", "Button", new Rectangle(100, 0, 100, 30),
                new Point(100, 0), new Size(100, 30), "MainGrid", "Grid"),
            // text over a button is a legal WPF overlay (watermark/badge)
            CreateControl("Badge", "TextBlock", new Rectangle(80, 5, 40, 20),
                new Point(80, 5), new Size(40, 20), "MainGrid", "Grid")
        };

        Assert.AreEqual(0, ControlOverlapRule.Check(controls).Count);
    }

    [TestMethod]
    public void ControlOverlapRule_Check_DifferentParents_ReturnsNoIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("Btn1", "Button", new Rectangle(10, 10, 100, 30),
                new Point(10, 10), new Size(100, 30), "PanelA", "StackPanel"),
            CreateControl("Btn2", "Button", new Rectangle(20, 10, 100, 30),
                new Point(20, 10), new Size(100, 30), "PanelB", "StackPanel")
        };

        Assert.AreEqual(0, ControlOverlapRule.Check(controls).Count);
    }

    // --- WPF005: MissingAutomationName ---

    private static ControlRect Named(string name, string type,
        string? accessibleName = null, string? toolTip = null)
    {
        return new ControlRect(name, type, new Rectangle(0, 0, 80, 30), new Point(0, 0), new Size(80, 30),
            DockStyle.None, AnchorStyles.None, false,
            new Padding(0), 0, 0, 0, 0,
            true, true, "Root", "Grid", 0,
            accessibleName: accessibleName, accessibleDescription: toolTip);
    }

    [TestMethod]
    public void MissingAutomationNameRule_Check_IconOnlyButton_ReturnsWarning()
    {
        var controls = new List<ControlRect> { Named("deleteButton", "Button") };

        var issues = MissingAutomationNameRule.Check(controls);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("WPF005", issues[0].RuleId);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
    }

    [TestMethod]
    public void MissingAutomationNameRule_Check_NameOrToolTip_ReturnsNoIssue()
    {
        var controls = new List<ControlRect>
        {
            Named("okBtn", "Button", accessibleName: "OK"),
            Named("hintBtn", "Button", toolTip: "Saves the document"),
        };

        Assert.AreEqual(0, MissingAutomationNameRule.Check(controls).Count);
    }

    [TestMethod]
    public void MissingAutomationNameRule_Check_NonInteractive_ReturnsNoIssue()
    {
        var controls = new List<ControlRect>
        {
            Named("decorBorder", "Border"),
            Named("titleText", "TextBlock"),
        };

        Assert.AreEqual(0, MissingAutomationNameRule.Check(controls).Count);
    }
}
