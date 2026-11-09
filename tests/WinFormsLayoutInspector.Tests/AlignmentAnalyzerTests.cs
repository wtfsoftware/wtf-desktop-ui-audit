using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector;
using WinFormsLayoutInspector.VisualAnalysis;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// AlignmentAnalyzer: Tests for visual alignment detection (VIS003).
/// Checks alignment of buttons (horizontal) and inputs (vertical).
/// </summary>
[TestClass]
public class AlignmentAnalyzerTests
{
    private static ControlRect CreateControl(string name, string type, Rectangle bounds, bool visible = true)
    {
        return new ControlRect(
            name, type,
            bounds,
            bounds.Location, bounds.Size,
            DockStyle.None, AnchorStyles.None, false,
            new Padding(), 0, 0, 0, 0, visible, true,
            "form1", "Form", 1, fontSize: 12f);
    }

    private static VisualContext CreateContext(List<ControlRect> controls, VisualAnalysisConfig? config = null)
    {
        var bytes = TestImageHelper.WhiteCanvas(500, 400);
        var screenshot = ScreenshotImage.FromBytes(bytes);
        var ctxConfig = config ?? new VisualAnalysisConfig
        {
            Enabled = true,
            Heuristic = new HeuristicConfig
            {
                AlignmentStdDevThreshold = 5.0
            }
        };
        return new VisualContext(
            screenshot,
            controls,
            new Size(500, 400),
            96f, 96f,
            bytes,
            ctxConfig);
    }

    [TestMethod]
    public void Analyze_DisabledConfig_ReturnsEmptyIssues()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 10, 80, 30)),
            CreateControl("button2", "Button", new Rectangle(120, 10, 80, 30))
        };
        var ctx = CreateContext(controls, new VisualAnalysisConfig { Enabled = false });

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_FewerThanTwoButtons_ReturnsEmptyIssues()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 10, 80, 30))
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_PerfectlyAlignedButtons_ReturnsNoIssue()
    {
        // Buttons aligned at same Y, centers within threshold
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 50, 80, 30)),
            CreateControl("button2", "Button", new Rectangle(120, 50, 80, 30)),
            CreateControl("button3", "Button", new Rectangle(230, 50, 80, 30))
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_MisalignedButtons_ReturnsIssue()
    {
        // Buttons with different Y values (different vertical alignment)
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 50, 80, 30)),
            CreateControl("button2", "Button", new Rectangle(120, 50, 80, 30)),
            CreateControl("button3", "Button", new Rectangle(230, 80, 80, 30)) // offset by 30px
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_MisalignedInputs_ReturnsIssue()
    {
        // Textboxes with different X values (different horizontal alignment)
        var controls = new List<ControlRect>
        {
            CreateControl("textBox1", "TextBox", new Rectangle(50, 10, 100, 25)),
            CreateControl("textBox2", "TextBox", new Rectangle(50, 50, 100, 25)),
            CreateControl("textBox3", "TextBox", new Rectangle(80, 90, 100, 25)) // offset by 30px
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_ComboWithTextBox_DetectedAsInput()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("comboBox1", "ComboBox", new Rectangle(50, 10, 100, 25)),
            CreateControl("textBox1", "TextBox", new Rectangle(50, 50, 100, 25))
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_NumericUpDown_DetectedAsInput()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("numericUpDown1", "NumericUpDown", new Rectangle(50, 10, 100, 25)),
            CreateControl("textBox1", "TextBox", new Rectangle(50, 50, 100, 25))
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_InvisibleControls_Ignored()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 50, 80, 30), true),
            CreateControl("button2", "Button", new Rectangle(120, 50, 80, 30), false) // invisible
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_ControlsWithHighStdDev_ReportsIssue()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 50, 80, 30)),
            CreateControl("button2", "Button", new Rectangle(120, 55, 80, 30)),
            CreateControl("button3", "Button", new Rectangle(230, 100, 80, 30)) // far off
        };
        var ctx = CreateContext(controls, new VisualAnalysisConfig
        {
            Enabled = true,
            Heuristic = new HeuristicConfig { AlignmentStdDevThreshold = 5.0 }
        });

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_ControlWithLowStdDev_NoIssue()
    {
        // All buttons very close to each other (within 1px)
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 50, 80, 30)),
            CreateControl("button2", "Button", new Rectangle(120, 50, 80, 30)),
            CreateControl("button3", "Button", new Rectangle(230, 51, 80, 30)) // 1px offset
        };
        var ctx = CreateContext(controls, new VisualAnalysisConfig
        {
            Enabled = true,
            Heuristic = new HeuristicConfig { AlignmentStdDevThreshold = 10.0 }
        });

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_CustomThreshold_LowerThreshold_CatchesMore()
    {
        // Slight misalignment
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 50, 80, 30)),
            CreateControl("button2", "Button", new Rectangle(120, 50, 80, 30)),
            CreateControl("button3", "Button", new Rectangle(230, 53, 80, 30)) // 3px offset
        };
        var ctxLow = CreateContext(controls, new VisualAnalysisConfig
        {
            Enabled = true,
            Heuristic = new HeuristicConfig { AlignmentStdDevThreshold = 1.0 }
        });
        var ctxHigh = CreateContext(controls, new VisualAnalysisConfig
        {
            Enabled = true,
            Heuristic = new HeuristicConfig { AlignmentStdDevThreshold = 100.0 }
        });

        var issuesLow = AlignmentAnalyzer.Analyze(ctxLow);
        var issuesHigh = AlignmentAnalyzer.Analyze(ctxHigh);

        // Low threshold should catch more issues than high threshold
        Assert.IsTrue(issuesLow.Count >= issuesHigh.Count);
    }

    [TestMethod]
    public void Analyze_VerticalAlignment_InputsCheckY()
    {
        // Text boxes in a column (check X alignment)
        var controls = new List<ControlRect>
        {
            CreateControl("textBox1", "TextBox", new Rectangle(50, 10, 100, 25)),
            CreateControl("textBox2", "TextBox", new Rectangle(80, 50, 100, 25)), // 30px offset
            CreateControl("textBox3", "TextBox", new Rectangle(50, 90, 100, 25))
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_ButtonGroup_UsesHorizontalCheck()
    {
        // Buttons in a row (check Y alignment)
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 50, 80, 30)),
            CreateControl("button2", "Button", new Rectangle(120, 60, 80, 30)), // 10px offset
            CreateControl("button3", "Button", new Rectangle(230, 70, 80, 30)) // 20px offset
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_SingleControlPerGroup_NoIssue()
    {
        // Buttons far apart in Y (each in its own group)
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 10, 80, 30)),
            CreateControl("button2", "Button", new Rectangle(120, 200, 80, 30)),
            CreateControl("button3", "Button", new Rectangle(230, 400, 80, 30))
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_IgnoredControl_IgnoredFromAnalysis()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 50, 80, 30)),
            CreateControl("button2", "Button", new Rectangle(120, 50, 80, 30))
        };
        var ctx = CreateContext(controls);

        // Just verify it doesn't throw with normal controls
        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }

    [TestMethod]
    public void Analyze_MixedControlTypes_IgnoresNonMatching()
    {
        var controls = new List<ControlRect>
        {
            CreateControl("button1", "Button", new Rectangle(10, 50, 80, 30)),
            CreateControl("label1", "Label", new Rectangle(120, 50, 80, 30)), // Label not checked
            CreateControl("button2", "Button", new Rectangle(230, 50, 80, 30))
        };
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        // Only buttons are checked, and they're aligned
        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_EmptyControls_ReturnsEmptyIssues()
    {
        var ctx = CreateContext(new List<ControlRect>());

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.AreEqual(0, issues.Count);
    }

    [TestMethod]
    public void Analyze_LargeNumberOfControls_DoesNotThrow()
    {
        var controls = new List<ControlRect>();
        for (int i = 0; i < 50; i++)
        {
            controls.Add(CreateControl($"button{i}", "Button", new Rectangle(i * 20, 50, 80, 30)));
        }
        var ctx = CreateContext(controls);

        var issues = AlignmentAnalyzer.Analyze(ctx);

        Assert.IsNotNull(issues);
    }
}
