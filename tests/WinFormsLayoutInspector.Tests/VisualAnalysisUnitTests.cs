using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector.Headless.Rules;
using WinFormsLayoutInspector.Rules;
using WinFormsLayoutInspector.Snapshot;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Tests for VisualContext — control lookup and ignore logic.
/// </summary>
[TestClass]
public class VisualContextTests
{
    private static byte[] WhiteImage(int w, int h) => TestImageHelper.WhiteCanvas(w, h);

    private VisualContext CreateContext(List<ControlRect> controls)
    {
        var png = WhiteImage(200, 200);
        var img = ScreenshotImage.FromBytes(png);
        var config = new VisualAnalysisConfig { Ignores = new VisualAnalysis.IgnoreConfig() };
        return new VisualContext(img, controls, new Size(200, 200), 96f, 96f, png, config);
    }

    [TestMethod]
    public void FindControlByName_Found_ReturnsControl()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var ctx = CreateContext(controls);
        var found = ctx.FindControlByName("btn1");
        Assert.IsNotNull(found);
        Assert.AreEqual("btn1", found.Name);
    }

    [TestMethod]
    public void FindControlByName_NotFound_ReturnsNull()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var ctx = CreateContext(controls);
        var found = ctx.FindControlByName("nonexistent");
        Assert.IsNull(found);
    }

    [TestMethod]
    public void FindControlByName_CaseInsensitive()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var ctx = CreateContext(controls);
        var found = ctx.FindControlByName("BTN1");
        Assert.IsNotNull(found);
    }

    [TestMethod]
    public void FindControlByType_Found_ReturnsControl()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("lbl1", "Label", new Rectangle(10, 50, 100, 20), Point.Empty, new Size(100, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var ctx = CreateContext(controls);
        var found = ctx.FindControlByType("Button");
        Assert.IsNotNull(found);
        Assert.AreEqual("Button", found.Type);
    }

    [TestMethod]
    public void FindControlByType_NotFound_ReturnsNull()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var ctx = CreateContext(controls);
        var found = ctx.FindControlByType("TextBox");
        Assert.IsNull(found);
    }

    [TestMethod]
    public void FindControlsByType_ReturnsAllMatching()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("btn2", "Button", new Rectangle(120, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0),
            new("lbl1", "Label", new Rectangle(10, 50, 100, 20), Point.Empty, new Size(100, 20),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var ctx = CreateContext(controls);
        var found = ctx.FindControlsByType("Button");
        Assert.AreEqual(2, found.Count);
        Assert.IsTrue(found.All(c => c.Type == "Button"));
    }

    [TestMethod]
    public void FindControlsByType_EmptyResult()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var ctx = CreateContext(controls);
        var found = ctx.FindControlsByType("TextBox");
        Assert.AreEqual(0, found.Count);
    }

    [TestMethod]
    public void ShouldIgnore_ControlNameMatch_ReturnsTrue()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var config = new VisualAnalysisConfig
        {
            Ignores = new VisualAnalysis.IgnoreConfig { ControlNames = new List<string> { "btn1" } }
        };
        var png = WhiteImage(200, 200);
        var img = ScreenshotImage.FromBytes(png);
        var ctx = new VisualContext(img, controls, new Size(200, 200), 96f, 96f, png, config);
        Assert.IsTrue(ctx.ShouldIgnoreControl(controls[0]));
    }

    [TestMethod]
    public void ShouldIgnore_ControlTypeMatch_ReturnsTrue()
    {
        var controls = new List<ControlRect>
        {
            new("pictureBox1", "PictureBox", new Rectangle(10, 10, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var config = new VisualAnalysisConfig
        {
            Ignores = new VisualAnalysis.IgnoreConfig { ControlTypes = new List<string> { "PictureBox" } }
        };
        var png = WhiteImage(200, 200);
        var img = ScreenshotImage.FromBytes(png);
        var ctx = new VisualContext(img, controls, new Size(200, 200), 96f, 96f, png, config);
        Assert.IsTrue(ctx.ShouldIgnoreControl(controls[0]));
    }

    [TestMethod]
    public void ShouldIgnore_NoMatch_ReturnsFalse()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var config = new VisualAnalysisConfig
        {
            Ignores = new VisualAnalysis.IgnoreConfig { ControlNames = new List<string> { "lbl1" }, ControlTypes = new List<string> { "Label" } }
        };
        var png = WhiteImage(200, 200);
        var img = ScreenshotImage.FromBytes(png);
        var ctx = new VisualContext(img, controls, new Size(200, 200), 96f, 96f, png, config);
        Assert.IsFalse(ctx.ShouldIgnoreControl(controls[0]));
    }

    [TestMethod]
    public void ShouldIgnore_NullIgnores_ReturnsFalse()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var config = new VisualAnalysisConfig { Ignores = null };
        var png = WhiteImage(200, 200);
        var img = ScreenshotImage.FromBytes(png);
        var ctx = new VisualContext(img, controls, new Size(200, 200), 96f, 96f, png, config);
        Assert.IsFalse(ctx.ShouldIgnoreControl(controls[0]));
    }

    [TestMethod]
    public void ShouldIgnore_CaseInsensitive()
    {
        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 30), Point.Empty, new Size(100, 30),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var config = new VisualAnalysisConfig
        {
            Ignores = new VisualAnalysis.IgnoreConfig { ControlNames = new List<string> { "BTN1" } }
        };
        var png = WhiteImage(200, 200);
        var img = ScreenshotImage.FromBytes(png);
        var ctx = new VisualContext(img, controls, new Size(200, 200), 96f, 96f, png, config);
        Assert.IsTrue(ctx.ShouldIgnoreControl(controls[0]));
    }
}

/// <summary>
/// Tests for VisualIssue factory methods and FromVisionBoxes.
/// </summary>
[TestClass]
public class VisualIssueTests
{
    [TestMethod]
    public void VisualIssue_DefaultValues()
    {
        var issue = new VisualIssue();
        Assert.AreEqual("", issue.RuleId);
        Assert.AreEqual("", issue.RuleName);
        Assert.AreEqual("", issue.Detail);
        Assert.IsNull(issue.ControlName);
        Assert.IsNull(issue.ControlType);
        Assert.IsNull(issue.Region);
        Assert.IsNull(issue.FixSuggestion);
        Assert.AreEqual(0, issue.Metadata.Count);
    }

    [TestMethod]
    public void VisualIssue_Create_SetsAllFields()
    {
        var region = new WinFormsLayoutInspector.Rect(10, 20, 100, 100);
        var issue = VisualIssue.Create(
            ruleId: "VIS001",
            ruleName: "EmptyArea",
            severity: Severity.Warning,
            detail: "Large empty region detected",
            controlName: "panel1",
            controlType: "Panel",
            region: region,
            fixSuggestion: "Add content or reduce container size");

        Assert.AreEqual("VIS001", issue.RuleId);
        Assert.AreEqual("EmptyArea", issue.RuleName);
        Assert.AreEqual(Severity.Warning, issue.Severity);
        Assert.AreEqual("Large empty region detected", issue.Detail);
        Assert.AreEqual("panel1", issue.ControlName);
        Assert.AreEqual("Panel", issue.ControlType);
        Assert.IsNotNull(issue.Region);
        Assert.AreEqual(10, issue.Region.Value.X);
        Assert.AreEqual("Add content or reduce container size", issue.FixSuggestion);
    }

    [TestMethod]
    public void VisualIssue_CreateWithMetadata_SetsMetadata()
    {
        var metadata = new Dictionary<string, object?>
        {
            { "area", 15000 },
            { "ratio", 0.35 }
        };
        var issue = VisualIssue.CreateWithMetadata(
            ruleId: "VIS006",
            ruleName: "DensityAnomaly",
            severity: Severity.Info,
            detail: "Unusual density pattern",
            metadata: metadata);

        Assert.AreEqual("VIS006", issue.RuleId);
        Assert.AreEqual("DensityAnomaly", issue.RuleName);
        Assert.AreEqual(Severity.Info, issue.Severity);
        Assert.AreEqual("Unusual density pattern", issue.Detail);
        Assert.AreEqual(2, issue.Metadata.Count);
        Assert.AreEqual(15000, issue.Metadata["area"]);
        Assert.AreEqual(0.35, issue.Metadata["ratio"]);
    }

    [TestMethod]
    public void VisualIssue_FromVisionBoxes_EmptyResult_ReturnsEmpty()
    {
        var result = new VisionAnalysisResult();
        var issues = VisualIssue.FromVisionBoxes(result);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void VisualIssue_FromVisionBoxes_NullResult_ReturnsEmpty()
    {
        var issues = VisualIssue.FromVisionBoxes(null!);
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void VisualIssue_FromVisionBoxes_ValidBox_CreatesIssue()
    {
        var result = new VisionAnalysisResult();
        result.Elements.Add(new UiElement
        {
            Label = "Button",
            X1 = 10, Y1 = 20, X2 = 80, Y2 = 45,
            Confidence = 0.95f
        });

        var issues = VisualIssue.FromVisionBoxes(result);
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("VIS008", issues[0].RuleId);
        Assert.AreEqual("VisionDetectedElement", issues[0].RuleName);
        Assert.AreEqual(Severity.Info, issues[0].Severity);
        Assert.IsTrue(issues[0].Detail.Contains("Button"));
        Assert.IsTrue(issues[0].Detail.Contains("0.95"));
        Assert.IsNotNull(issues[0].Region);
        Assert.AreEqual(10, issues[0].Region!.Value.X);
        Assert.AreEqual(20, issues[0].Region!.Value.Y);
        Assert.AreEqual(70, issues[0].Region!.Value.Width);
        Assert.AreEqual(25, issues[0].Region!.Value.Height);
    }

    [TestMethod]
    public void VisualIssue_FromVisionBoxes_LowConfidence_ReturnsWarning()
    {
        var result = new VisionAnalysisResult();
        result.Elements.Add(new UiElement
        {
            Label = "Button",
            X1 = 10, Y1 = 20, X2 = 80, Y2 = 45,
            Confidence = 0.3f
        });

        var issues = VisualIssue.FromVisionBoxes(result);
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual(Severity.Warning, issues[0].Severity);
    }

    [TestMethod]
    public void VisualIssue_FromVisionBoxes_ZeroSizeBox_Skipped()
    {
        var result = new VisionAnalysisResult();
        result.Elements.Add(new UiElement
        {
            Label = "Button",
            X1 = 10, Y1 = 20, X2 = 10, Y2 = 20,
            Confidence = 0.9f
        });

        var issues = VisualIssue.FromVisionBoxes(result);
        Assert.AreEqual(0, issues.Count, "Zero-size box should be skipped");
    }

    [TestMethod]
    public void VisualIssue_FromVisionBoxes_NegativeSizeBox_Skipped()
    {
        var result = new VisionAnalysisResult();
        result.Elements.Add(new UiElement
        {
            Label = "Button",
            X1 = 80, Y1 = 45, X2 = 10, Y2 = 20,
            Confidence = 0.9f
        });

        var issues = VisualIssue.FromVisionBoxes(result);
        Assert.AreEqual(0, issues.Count, "Negative-size box should be skipped");
    }

    [TestMethod]
    public void VisualIssue_FromVisionBoxes_MultipleBoxes_CreatesMultipleIssues()
    {
        var result = new VisionAnalysisResult();
        result.Elements.Add(new UiElement { Label = "Button", X1 = 10, Y1 = 20, X2 = 80, Y2 = 45, Confidence = 0.9f });
        result.Elements.Add(new UiElement { Label = "TextBox", X1 = 90, Y1 = 20, X2 = 200, Y2 = 45, Confidence = 0.85f });

        var issues = VisualIssue.FromVisionBoxes(result);
        Assert.AreEqual(2, issues.Count);
    }

    [TestMethod]
    public void VisualIssue_FromVisionBoxes_WithMatchingControl_SetsControlName()
    {
        var result = new VisionAnalysisResult();
        result.Elements.Add(new UiElement
        {
            Label = "Button",
            X1 = 30, Y1 = 30, X2 = 60, Y2 = 50,
            Confidence = 0.9f
        });

        var controls = new List<ControlRect>
        {
            new("btn1", "Button", new Rectangle(10, 10, 100, 100), Point.Empty, new Size(100, 100),
                DockStyle.None, AnchorStyles.None, true, Padding.Empty, 0, 0, 0, 0, true, true, "form1", "Form", 0)
        };
        var png = TestImageHelper.WhiteCanvas(200, 200);
        var img = ScreenshotImage.FromBytes(png);
        var config = new VisualAnalysisConfig();
        var ctx = new VisualContext(img, controls, new Size(200, 200), 96f, 96f, png, config);

        var issues = VisualIssue.FromVisionBoxes(result, ctx);
        Assert.AreEqual(1, issues.Count);
        Assert.AreEqual("btn1", issues[0].ControlName);
    }

    [TestMethod]
    public void VisualIssue_FromVisionBoxes_WithMetadata_SetsConfidence()
    {
        var result = new VisionAnalysisResult();
        result.Elements.Add(new UiElement
        {
            Label = "Button",
            X1 = 10, Y1 = 20, X2 = 80, Y2 = 45,
            Confidence = 0.88f
        });

        var issues = VisualIssue.FromVisionBoxes(result);
        Assert.IsTrue(issues[0].Metadata.ContainsKey("label"));
        Assert.IsTrue(issues[0].Metadata.ContainsKey("confidence"));
        Assert.AreEqual(0.88f, issues[0].Metadata["confidence"]);
    }
}
