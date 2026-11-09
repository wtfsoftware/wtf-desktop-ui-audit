using System.Drawing;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.Headless.AvaloniaRules;
using WinFormsLayoutInspector.Rules;

namespace WinFormsLayoutInspector.Avalonia.Tests;

[TestClass]
public class AvaloniaRuleTests
{
    private ControlRect CreateControlRect(string name, string type, int x, int y, int width, int height, int parentMarginLeft = 0, int parentMarginTop = 0, string? parentName = null, string? parentType = null)
    {
        var rect = new System.Drawing.Rectangle(x, y, width, height);
        var size = new System.Drawing.Size(width, height);
        var location = new System.Drawing.Point(x, y);

        return new ControlRect(
            name, type, rect, location, size,
            System.Windows.Forms.DockStyle.None,
            System.Windows.Forms.AnchorStyles.None,
            false,
            new System.Windows.Forms.Padding(parentMarginLeft, parentMarginTop, 0, 0),
            parentMarginLeft, parentMarginTop, 0, 0,
            true, true,
            parentName, parentType,
            1, accessibleName: name);
    }

    [TestMethod]
    public void AlignmentConflictRule_Grid_OverlappingControls_DetectsIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Button1", "Button", 10, 10, 50, 30, 10, 10, "MainGrid", "Grid"),
            CreateControlRect("Button2", "Button", 10, 10, 60, 20, 10, 10, "MainGrid", "Grid")
        };

        var issues = AlignmentConflictRule.Check(controls);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("AVAL001", issues[0].RuleId);
        Assert.AreEqual("Button1", issues[0].ControlName);
    }

    [TestMethod]
    public void AlignmentConflictRule_Grid_DistinctPositions_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Button1", "Button", 10, 10, 50, 30, 10, 10, "MainGrid", "Grid"),
            CreateControlRect("Button2", "Button", 70, 10, 60, 20, 10, 10, "MainGrid", "Grid")
        };

        var issues = AlignmentConflictRule.Check(controls);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void AlignmentConflictRule_StackPanel_FixedSize_DetectsIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("LargeControl", "Border", 10, 10, 800, 600, 0, 0, "MainPanel", "StackPanel")
        };

        var issues = AlignmentConflictRule.Check(controls);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("AVAL001", issues[0].RuleId);
        Assert.AreEqual("LargeControl", issues[0].ControlName);
    }

    [TestMethod]
    public void AlignmentConflictRule_StackPanel_NormalSize_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("NormalControl", "Button", 10, 10, 100, 30, 0, 0, "MainPanel", "StackPanel")
        };

        var issues = AlignmentConflictRule.Check(controls);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void MarginOverflowRule_ExcessiveMargin_DetectsIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Button1", "Button", 10, 10, 50, 30, 60, 0, "Form1", "Form")
        };
        var formSize = new Size(400, 300);

        var issues = MarginOverflowRule.Check(controls, formSize);

        Assert.IsTrue(issues.Count >= 1);
        Assert.AreEqual("AVAL002", issues[0].RuleId);
    }

    [TestMethod]
    public void MarginOverflowRule_WithinBounds_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Button1", "Button", 10, 10, 50, 30, 5, 5, "Form1", "Form")
        };
        var formSize = new Size(400, 300);

        var issues = MarginOverflowRule.Check(controls, formSize);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void MarginOverflowRule_ExceedsFormBoundary_DetectsIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Button1", "Button", 300, 10, 150, 30, 10, 0, "Form1", "Form")
        };
        var formSize = new Size(400, 300);

        var issues = MarginOverflowRule.Check(controls, formSize);

        var overflowIssues = issues.Where(i => i.RuleId == "AVAL002" && i.Severity == Severity.Error).ToList();
        Assert.IsTrue(overflowIssues.Count >= 1);
        Assert.AreEqual("Button1", overflowIssues[0].ControlName);
    }

    [TestMethod]
    public void CanvasDetachmentRule_MultipleAtOrigin_DetectsIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Button1", "Button", 0, 0, 50, 30, 0, 0, "Canvas1", "Canvas"),
            CreateControlRect("Button2", "Button", 2, 3, 60, 20, 0, 0, "Canvas1", "Canvas")
        };

        var issues = CanvasDetachmentRule.Check(controls);

        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("AVAL003", issues[0].RuleId);
        Assert.IsTrue(issues[0].Detail.Contains("Canvas children at origin"));
    }

    [TestMethod]
    public void CanvasDetachmentRule_NotCanvasParent_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Button1", "Button", 0, 0, 50, 30, 0, 0, "Panel1", "StackPanel"),
            CreateControlRect("Button2", "Button", 2, 3, 60, 20, 0, 0, "Panel1", "StackPanel")
        };

        var issues = CanvasDetachmentRule.Check(controls);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void CanvasDetachmentRule_SingleChild_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Button1", "Button", 0, 0, 50, 30, 0, 0, "Canvas1", "Canvas")
        };

        var issues = CanvasDetachmentRule.Check(controls);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void CanvasDetachmentRule_PositionedChildren_NoIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Button1", "Button", 0, 0, 50, 30, 0, 0, "Canvas1", "Canvas"),
            CreateControlRect("Button2", "Button", 100, 100, 60, 20, 0, 0, "Canvas1", "Canvas")
        };

        var issues = CanvasDetachmentRule.Check(controls);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void RuleInterface_AvaloniaRules_HaveCorrectIds()
    {
        var alignmentRule = new AlignmentConflictRule();
        Assert.AreEqual("AVAL001", alignmentRule.RuleId);
        Assert.AreEqual("AlignmentConflict", alignmentRule.RuleName);
        Assert.AreEqual(Severity.Warning, alignmentRule.DefaultSeverity);
        Assert.IsTrue(alignmentRule.IsEnabled);

        var marginRule = new MarginOverflowRule();
        Assert.AreEqual("AVAL002", marginRule.RuleId);
        Assert.AreEqual("MarginOverflow", marginRule.RuleName);
        Assert.AreEqual(Severity.Warning, marginRule.DefaultSeverity);

        var canvasRule = new CanvasDetachmentRule();
        Assert.AreEqual("AVAL003", canvasRule.RuleId);
        Assert.AreEqual("CanvasDetachment", canvasRule.RuleName);
        Assert.AreEqual(Severity.Error, canvasRule.DefaultSeverity);
    }

    [TestMethod]
    public void RuleContext_WithAvaloniaControls_CheckSucceeds()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Button1", "Button", 10, 10, 50, 30, 0, 0, "Form1", "Form")
        };
        var registry = new RuleRegistry();
        var context = new RuleContext(controls, new Size(400, 300), 96f, 96f, 10, registry);

        var alignmentRule = new AlignmentConflictRule();
        var issues = alignmentRule.Check(context);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void AllAvaloniaRules_PassOnCleanLayout()
    {
        var controls = new List<ControlRect>
        {
            CreateControlRect("Panel1", "Panel", 0, 0, 400, 200, 0, 0, "Form1", "Form"),
            CreateControlRect("Button1", "Button", 10, 10, 80, 25, 0, 0, "Panel1", "Panel"),
            CreateControlRect("Button2", "Button", 100, 10, 80, 25, 0, 0, "Panel1", "Panel"),
            CreateControlRect("TextBox1", "TextBox", 10, 50, 200, 25, 0, 0, "Panel1", "Panel"),
            CreateControlRect("Label1", "Label", 10, 80, 100, 20, 0, 0, "Panel1", "Panel")
        };

        var registry = new RuleRegistry()
            .Register<AlignmentConflictRule>()
            .Register<MarginOverflowRule>()
            .Register<CanvasDetachmentRule>();

        var context = new RuleContext(controls, new Size(400, 300), 96f, 96f, 10, registry);
        var issues = registry.Execute(context);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void AvaloniaWalker_ModelProducesCorrectBounds()
    {
        var rect = new AvaloniaControlRect(
            "TestControl",
            "Button",
            new global::Avalonia.Rect(10, 20, 100, 50),
            100, 50,
            global::Avalonia.Layout.HorizontalAlignment.Left,
            global::Avalonia.Layout.VerticalAlignment.Top,
            new global::Avalonia.Thickness(5, 10, 15, 20),
            new global::Avalonia.Thickness(),
            true,
            true,
            "Parent",
            "Panel",
            1,
            14.0,
            "TestControl",
            "A tooltip",
            1.0,
            null, null, null,
            null, null,
            null, null);

        Assert.AreEqual("TestControl", rect.Name);
        Assert.AreEqual("Button", rect.Type);
        Assert.AreEqual(10, rect.Bounds.X);
        Assert.AreEqual(20, rect.Bounds.Y);
        Assert.AreEqual(100, rect.Width);
        Assert.AreEqual(50, rect.Height);
        Assert.AreEqual(5, rect.Margin.Left);
        Assert.AreEqual(10, rect.Margin.Top);
        Assert.AreEqual(15, rect.Margin.Right);
        Assert.AreEqual(20, rect.Margin.Bottom);
        Assert.AreEqual(14.0, rect.FontSize);
        Assert.AreEqual("TestControl", rect.AccessibleName);
        Assert.AreEqual("A tooltip", rect.ToolTip);
        Assert.AreEqual("Parent", rect.ParentName);
        Assert.AreEqual(1, rect.Depth);
    }
}
