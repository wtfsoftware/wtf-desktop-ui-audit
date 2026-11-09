using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Unit tests for LayoutIssue factory methods (Create, CreateForSource, CreateWithRegion).
/// Tests the data structure before passing it to reporters.
/// </summary>
[TestClass]
public class LayoutIssueTests
{
    [TestMethod]
    public void Create_DefaultValues_EmptyStrings()
    {
        var issue = new LayoutIssue();
        Assert.AreEqual("", issue.RuleId);
        Assert.AreEqual("", issue.RuleName);
        Assert.AreEqual("", issue.Detail);
        Assert.IsNull(issue.FilePath);
        Assert.IsNull(issue.Line);
        Assert.IsNull(issue.ControlName);
        Assert.IsNull(issue.ControlType);
        Assert.IsNull(issue.FixSuggestion);
        Assert.IsNull(issue.Region);
    }

    [TestMethod]
    public void Create_Factory_SetsAllFields()
    {
        var issue = LayoutIssue.Create(
            "L001",
            "NoOverlaps",
            Severity.Error,
            "btn1",
            "Button",
            "button1 overlaps button2",
            "Move button2 to (100, 10)");
        Assert.AreEqual("L001", issue.RuleId);
        Assert.AreEqual("NoOverlaps", issue.RuleName);
        Assert.AreEqual(Severity.Error, issue.Severity);
        Assert.AreEqual("btn1", issue.ControlName);
        Assert.AreEqual("Button", issue.ControlType);
        Assert.AreEqual("button1 overlaps button2", issue.Detail);
        Assert.AreEqual("Move button2 to (100, 10)", issue.FixSuggestion);
    }

    [TestMethod]
    public void Create_Factory_NullOptionalFields()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning);
        Assert.AreEqual("L003", issue.RuleId);
        Assert.AreEqual("NoGaps", issue.RuleName);
        Assert.AreEqual(Severity.Warning, issue.Severity);
        Assert.IsNull(issue.ControlName);
        Assert.AreEqual("", issue.Detail);
        Assert.IsNull(issue.FixSuggestion);
    }

    [TestMethod]
    public void Create_Factory_InfoSeverity()
    {
        var issue = LayoutIssue.Create("L006", "AutoSizeCorrect", Severity.Info, "lbl1", "Label", "AutoSize is correct");
        Assert.AreEqual(Severity.Info, issue.Severity);
    }

    [TestMethod]
    public void Create_Factory_WarningSeverity()
    {
        var issue = LayoutIssue.Create("L003", "NoGaps", Severity.Warning, "panel1", "Panel", "Gap detected");
        Assert.AreEqual(Severity.Warning, issue.Severity);
    }

    [TestMethod]
    public void CreateForSource_SetsFileAndLine()
    {
        var issue = LayoutIssue.CreateForSource(
            "WFL001",
            "UnparentedWidth",
            Severity.Error,
            "MainForm.Designer.cs",
            42,
            "btn1",
            "Button",
            "Width set without parent anchor");
        Assert.AreEqual("WFL001", issue.RuleId);
        Assert.AreEqual("UnparentedWidth", issue.RuleName);
        Assert.AreEqual(Severity.Error, issue.Severity);
        Assert.AreEqual("MainForm.Designer.cs", issue.FilePath);
        Assert.AreEqual(42, issue.Line);
        Assert.AreEqual("btn1", issue.ControlName);
        Assert.AreEqual("Button", issue.ControlType);
    }

    [TestMethod]
    public void CreateForSource_WithoutControlInfo()
    {
        var issue = LayoutIssue.CreateForSource(
            "WFL002",
            "AutoSizeConflict",
            Severity.Warning,
            "SettingsForm.Designer.cs",
            55);
        Assert.AreEqual("WFL002", issue.RuleId);
        Assert.AreEqual("MainForm.Designer.cs" != "SettingsForm.Designer.cs", true);
        Assert.AreEqual("SettingsForm.Designer.cs", issue.FilePath);
        Assert.AreEqual(55, issue.Line);
        Assert.IsNull(issue.ControlName);
    }

    [TestMethod]
    public void CreateForSource_NullLine()
    {
        var issue = LayoutIssue.CreateForSource(
            "WFL003",
            "DockConflict",
            Severity.Warning,
            "Form.cs",
            null);
        Assert.IsNull(issue.Line);
    }

    [TestMethod]
    public void CreateWithRegion_SetsRegion()
    {
        var region = new Rect(10, 20, 100, 100);
        var issue = LayoutIssue.CreateWithRegion(
            "VIS001",
            "EmptyArea",
            Severity.Warning,
            region,
            "form1",
            "Form",
            "Large empty region detected");
        Assert.AreEqual("VIS001", issue.RuleId);
        Assert.AreEqual("EmptyArea", issue.RuleName);
        Assert.AreEqual(Severity.Warning, issue.Severity);
        Assert.IsNotNull(issue.Region);
        Assert.AreEqual(10, issue.Region.Value.X);
        Assert.AreEqual(20, issue.Region.Value.Y);
        Assert.AreEqual(100, issue.Region.Value.Width);
        Assert.AreEqual(100, issue.Region.Value.Height);
        Assert.AreEqual("form1", issue.ControlName);
        Assert.AreEqual("Form", issue.ControlType);
        Assert.AreEqual("Large empty region detected", issue.Detail);
    }

    [TestMethod]
    public void CreateWithRegion_ZeroSizeRegion()
    {
        var region = new Rect(0, 0, 0, 0);
        var issue = LayoutIssue.CreateWithRegion(
            "VIS001",
            "EmptyArea",
            Severity.Warning,
            region);
        Assert.IsNotNull(issue.Region);
        Assert.IsTrue(issue.Region.Value.IsEmpty);
    }

    [TestMethod]
    public void CreateWithRegion_NegativeCoordinates()
    {
        var region = new Rect(-10, -20, 100, 100);
        var issue = LayoutIssue.CreateWithRegion(
            "VIS001",
            "EmptyArea",
            Severity.Warning,
            region);
        Assert.IsNotNull(issue.Region);
        Assert.AreEqual(-10, issue.Region.Value.X);
        Assert.AreEqual(-20, issue.Region.Value.Y);
    }

    [TestMethod]
    public void CreateWithRegion_WithoutControlInfo()
    {
        var region = new Rect(50, 50, 200, 200);
        var issue = LayoutIssue.CreateWithRegion(
            "VIS005",
            "Clipping",
            Severity.Error,
            region,
            detail: "Content clipped");
        Assert.AreEqual("VIS005", issue.RuleId);
        Assert.IsNull(issue.ControlName);
        Assert.AreEqual("Content clipped", issue.Detail);
    }

    [TestMethod]
    public void Create_WithEmptyDetail()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error);
        Assert.AreEqual("", issue.Detail);
    }

    [TestMethod]
    public void Create_WithNullFixSuggestion()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap");
        Assert.IsNull(issue.FixSuggestion);
    }

    [TestMethod]
    public void CreateForSource_AllFieldsFilled()
    {
        var issue = LayoutIssue.CreateForSource(
            "WFL001",
            "UnparentedWidth",
            Severity.Error,
            "MainForm.Designer.cs",
            42,
            "btn1",
            "Button",
            "Width set without parent anchor",
            "Remove Width assignment, set Anchor instead");
        Assert.AreEqual("WFL001", issue.RuleId);
        Assert.AreEqual("UnparentedWidth", issue.RuleName);
        Assert.AreEqual(Severity.Error, issue.Severity);
        Assert.AreEqual("MainForm.Designer.cs", issue.FilePath);
        Assert.AreEqual(42, issue.Line);
        Assert.AreEqual("btn1", issue.ControlName);
        Assert.AreEqual("Button", issue.ControlType);
        Assert.AreEqual("Width set without parent anchor", issue.Detail);
        Assert.AreEqual("Remove Width assignment, set Anchor instead", issue.FixSuggestion);
    }

    [TestMethod]
    public void Create_BothControlNameAndType()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", "Button", "Overlap");
        Assert.AreEqual("btn1", issue.ControlName);
        Assert.AreEqual("Button", issue.ControlType);
    }

    [TestMethod]
    public void Create_OnlyControlName()
    {
        var issue = LayoutIssue.Create("L001", "NoOverlaps", Severity.Error, "btn1", detail: "Overlap");
        Assert.AreEqual("btn1", issue.ControlName);
        Assert.IsNull(issue.ControlType);
    }

    [TestMethod]
    public void Create_OnlyControlType()
    {
        // When using named params, we can omit controlName
        var issue = LayoutIssue.Create(
            ruleId: "L001",
            ruleName: "NoOverlaps",
            severity: Severity.Error,
            controlType: "Button",
            detail: "Button overlap");
        Assert.IsNull(issue.ControlName);
        Assert.AreEqual("Button", issue.ControlType);
    }

    [TestMethod]
    public void CreateForSource_DifferentSeverityLevels()
    {
        var errorIssue = LayoutIssue.CreateForSource("WFL001", "Test", Severity.Error, "f.cs", 1);
        var warningIssue = LayoutIssue.CreateForSource("WFL002", "Test", Severity.Warning, "f.cs", 2);
        var infoIssue = LayoutIssue.CreateForSource("WFL003", "Test", Severity.Info, "f.cs", 3);
        Assert.AreEqual(Severity.Error, errorIssue.Severity);
        Assert.AreEqual(Severity.Warning, warningIssue.Severity);
        Assert.AreEqual(Severity.Info, infoIssue.Severity);
    }

    [TestMethod]
    public void CreateWithRegion_ComplexRegion()
    {
        var region = new Rect(100, 200, 300, 400);
        var issue = LayoutIssue.CreateWithRegion(
            "VIS006",
            "LowDensity",
            Severity.Info,
            region,
            "panel1",
            "Panel",
            "Sparse control layout",
            "Add controls or reduce container size");
        Assert.IsNotNull(issue.Region);
        Assert.AreEqual(100, issue.Region.Value.X);
        Assert.AreEqual(200, issue.Region.Value.Y);
        Assert.AreEqual(300, issue.Region.Value.Width);
        Assert.AreEqual(400, issue.Region.Value.Height);
        Assert.AreEqual("panel1", issue.ControlName);
        Assert.AreEqual("Panel", issue.ControlType);
        Assert.AreEqual("Sparse control layout", issue.Detail);
        Assert.AreEqual("Add controls or reduce container size", issue.FixSuggestion);
    }
}
