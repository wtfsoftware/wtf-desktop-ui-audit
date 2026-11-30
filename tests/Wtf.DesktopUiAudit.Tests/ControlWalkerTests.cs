using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Wtf.DesktopUiAudit;
using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Unit tests for ControlWalker - recursive control tree geometry snapshot collection.
/// Uses STA threads for WinForms control creation.
/// </summary>
[TestClass]
public class ControlWalkerTests
{
    private static T RunInStaThread<T>(Func<T> func)
    {
        var result = default(T);
        var exception = default(System.Exception);
        var t = new Thread(() =>
        {
            try { result = func(); }
            catch (System.Exception ex) { exception = ex; }
        });
        t.SetApartmentState(ApartmentState.STA);
        t.Start();
        t.Join();
        if (exception != null) throw exception;
        return result!;
    }

    [TestMethod]
    public void Walk_DuplicateOrUnnamedSiblings_GetUniqueKeys()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            var panelA = new Panel(); // unnamed
            var panelB = new Panel(); // unnamed, same type name as panelA
            panelA.Controls.Add(new Button());
            panelB.Controls.Add(new Button());
            form.Controls.Add(panelA);
            form.Controls.Add(panelB);
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });

        var buttons = rects.Where(r => r.Type == "Button").ToList();
        Assert.AreEqual(2, buttons.Count);
        Assert.AreNotEqual(buttons[0].Name, buttons[1].Name, "unnamed siblings must not share a key");
        Assert.AreNotEqual(buttons[0].ParentName, buttons[1].ParentName,
            "unnamed duplicate containers must not merge — children of different panels would look like siblings");
    }

    [TestMethod]
    public void Walk_ReadsTabIndexAndFontFamily()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            using var btn = new Button { Name = "btnX", TabIndex = 7, Text = "Go", Font = new Font("Arial", 10f) };
            form.Controls.Add(btn);
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });

        var b = rects.Single(r => r.Name == "btnX");
        Assert.AreEqual(7, b.TabIndex);
        Assert.AreEqual("Arial", b.FontFamily);
    }

    [TestMethod]
    public void Walk_EmptyForm_ReturnsEmptyList()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(0, rects.Count);
    }

    [TestMethod]
    public void Walk_SingleControl_ReturnsOneRect()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            var btn = new Button { Name = "btn1", Bounds = new Rectangle(10, 10, 80, 25) };
            form.Controls.Add(btn);
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(1, rects.Count);
        Assert.AreEqual("btn1", rects[0].Name);
        Assert.AreEqual("Button", rects[0].Type);
        Assert.AreEqual(new Rectangle(10, 10, 80, 25), rects[0].Bounds);
        Assert.AreEqual("Form", rects[0].ParentType);
        Assert.AreEqual(0, rects[0].Depth);
    }

    [TestMethod]
    public void Walk_MultipleControls_ReturnsAllRects()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "btn1", Bounds = new Rectangle(10, 10, 80, 25) });
            form.Controls.Add(new TextBox { Name = "txt1", Bounds = new Rectangle(100, 10, 150, 25) });
            form.Controls.Add(new Label { Name = "lbl1", Bounds = new Rectangle(10, 50, 100, 20) });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(3, rects.Count);
        Assert.IsTrue(rects.Any(r => r.Name == "btn1"));
        Assert.IsTrue(rects.Any(r => r.Name == "txt1"));
        Assert.IsTrue(rects.Any(r => r.Name == "lbl1"));
    }

    [TestMethod]
    public void Walk_ControlWithChildren_ReturnsRecursiveRects()
    {
        var rects = RunInStaThread(() =>
        {
            using var panel = new Panel { Name = "panel1", Bounds = new Rectangle(0, 0, 300, 300) };
            panel.Controls.Add(new Button { Name = "btnChild", Bounds = new Rectangle(10, 10, 80, 25) });
            panel.Controls.Add(new Label { Name = "lblChild", Bounds = new Rectangle(100, 10, 100, 20) });
            panel.CreateControl();
            return ControlWalker.Walk(panel);
        });
        Assert.AreEqual(2, rects.Count);
        Assert.IsTrue(rects.Any(r => r.Name == "btnChild"));
        Assert.IsTrue(rects.Any(r => r.Name == "lblChild"));
        Assert.IsTrue(rects.All(r => r.ParentType == "Panel"));
    }

    [TestMethod]
    public void Walk_ContainerWithNoChildren_ReturnsEmptyList()
    {
        var rects = RunInStaThread(() =>
        {
            using var panel = new Panel { Name = "emptyPanel", Bounds = new Rectangle(0, 0, 300, 300) };
            panel.CreateControl();
            return ControlWalker.Walk(panel);
        });
        Assert.AreEqual(0, rects.Count);
    }

    [TestMethod]
    public void Walk_CapturesDockProperty()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "dockFill", Dock = DockStyle.Fill, Bounds = new Rectangle(10, 10, 80, 25) });
            form.Controls.Add(new Label { Name = "dockTop", Dock = DockStyle.Top, Bounds = new Rectangle(10, 10, 100, 20) });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        var fill = rects.First(r => r.Name == "dockFill");
        Assert.AreEqual(DockStyle.Fill, fill.Dock);
        var top = rects.First(r => r.Name == "dockTop");
        Assert.AreEqual(DockStyle.Top, top.Dock);
    }

    [TestMethod]
    public void Walk_CapturesAnchorProperty()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "anchorTL", Anchor = AnchorStyles.Top | AnchorStyles.Left });
            form.Controls.Add(new TextBox { Name = "anchorAll", Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        var tl = rects.First(r => r.Name == "anchorTL");
        Assert.AreEqual(AnchorStyles.Top | AnchorStyles.Left, tl.Anchor);
        var all = rects.First(r => r.Name == "anchorAll");
        Assert.AreEqual(AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right, all.Anchor);
    }

    [TestMethod]
    public void Walk_CapturesAutoSizeProperty()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            var autoBtn = new Button { Name = "autoBtn", AutoSize = true };
            var fixedBtn = new Button { Name = "fixedBtn", AutoSize = false };
            form.Controls.Add(autoBtn);
            form.Controls.Add(fixedBtn);
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.IsTrue(rects.First(r => r.Name == "autoBtn").AutoSize);
        Assert.IsFalse(rects.First(r => r.Name == "fixedBtn").AutoSize);
    }

    [TestMethod]
    public void Walk_CapturesPaddingProperty()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            var panel = new Panel { Name = "paddedPanel", Padding = new Padding(10, 20, 30, 40) };
            form.Controls.Add(panel);
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        var rect = rects.First(r => r.Name == "paddedPanel");
        Assert.AreEqual(10, rect.Padding.Left);
        Assert.AreEqual(20, rect.Padding.Top);
        Assert.AreEqual(30, rect.Padding.Right);
        Assert.AreEqual(40, rect.Padding.Bottom);
    }

    [TestMethod]
    public void Walk_CapturesFontSizeProperty()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            var largeLabel = new Label { Name = "largeLabel", Font = new System.Drawing.Font("Arial", 18f) };
            var smallLabel = new Label { Name = "smallLabel", Font = new System.Drawing.Font("Arial", 8f) };
            form.Controls.Add(largeLabel);
            form.Controls.Add(smallLabel);
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(18f, rects.First(r => r.Name == "largeLabel").FontSize);
        Assert.AreEqual(8f, rects.First(r => r.Name == "smallLabel").FontSize);
    }

    [TestMethod]
    public void Walk_CapturesTextProperty()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "labeledBtn", Text = "Click Me!" });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual("Click Me!", rects.First(r => r.Name == "labeledBtn").Text);
    }

    [TestMethod]
    public void Walk_CapturesEnabledProperty()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "enabledBtn", Enabled = true });
            form.Controls.Add(new Button { Name = "disabledBtn", Enabled = false });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.IsTrue(rects.First(r => r.Name == "enabledBtn").Enabled);
        Assert.IsFalse(rects.First(r => r.Name == "disabledBtn").Enabled);
    }

    [TestMethod]
    public void Walk_CapturesVisibleProperty()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "visibleBtn", Visible = true });
            form.Controls.Add(new Button { Name = "hiddenBtn", Visible = false });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(1, rects.Count);
        Assert.IsTrue(rects.All(r => r.Visible));
    }

    [TestMethod]
    public void Walk_CapturesTabStopProperty()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "tabBtn", TabStop = true });
            form.Controls.Add(new Button { Name = "noTabBtn", TabStop = false });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.IsTrue(rects.First(r => r.Name == "tabBtn").TabStop);
        Assert.IsFalse(rects.First(r => r.Name == "noTabBtn").TabStop);
    }

    [TestMethod]
    public void Walk_CapturesMarginProperty()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            var ctrl = new Button { Name = "marginedBtn", Margin = new Padding(5, 10, 15, 20) };
            form.Controls.Add(ctrl);
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        var rect = rects.First(r => r.Name == "marginedBtn");
        Assert.AreEqual(5, rect.MarginLeft);
        Assert.AreEqual(10, rect.MarginTop);
        Assert.AreEqual(15, rect.MarginRight);
        Assert.AreEqual(20, rect.MarginBottom);
    }

    [TestMethod]
    public void Walk_CapturesAccessibleName()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "accBtn", AccessibleName = "Access Me" });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual("Access Me", rects.First(r => r.Name == "accBtn").AccessibleName);
    }

    [TestMethod]
    public void Walk_CapturesAccessibleDescription()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "descBtn", AccessibleDescription = "A description" });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual("A description", rects.First(r => r.Name == "descBtn").AccessibleDescription);
    }

    [TestMethod]
    public void Walk_InvisibleParent_HidesChildren()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            using var panel = new Panel { Name = "hiddenPanel", Visible = false };
            panel.Controls.Add(new Button { Name = "childBtn" });
            form.Controls.Add(panel);
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(0, rects.Count);
    }

    [TestMethod]
    public void Walk_DeeplyNestedPanels_CapturesAllDepths()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            using var level0 = new Panel { Name = "panel0", Bounds = new Rectangle(0, 0, 400, 400) };
            level0.Controls.Add(new Button { Name = "btnOnLevel0" });
            using var level1 = new Panel { Name = "panel1", Bounds = new Rectangle(10, 10, 300, 300) };
            level1.Controls.Add(new Button { Name = "btnOnLevel1" });
            level0.Controls.Add(level1);
            using var level2 = new Panel { Name = "panel2", Bounds = new Rectangle(10, 10, 200, 200) };
            level2.Controls.Add(new Button { Name = "btnOnLevel2" });
            level1.Controls.Add(level2);
            form.Controls.Add(level0);
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(6, rects.Count);
        Assert.AreEqual(0, rects.First(r => r.Name == "panel0").Depth);
        Assert.AreEqual(1, rects.First(r => r.Name == "panel1").Depth);
        Assert.AreEqual(2, rects.First(r => r.Name == "panel2").Depth);
        Assert.AreEqual("Form", rects.First(r => r.Name == "panel0").ParentType);
        Assert.AreEqual("panel0", rects.First(r => r.Name == "panel1").ParentName);
        Assert.AreEqual("panel1", rects.First(r => r.Name == "panel2").ParentName);
    }

    [TestMethod]
    public void Walk_VeryDeepNesting_CorrectDepthAtEachLevel()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            Control? currentParent = form;
            for (int i = 0; i < 5; i++)
            {
                var panel = new Panel { Name = $"deepPanel{i}" };
                currentParent!.Controls.Add(panel);
                currentParent = panel;
            }
            form.Show();
            Application.DoEvents();
            form.CreateControl();
            foreach (Control c in form.Controls)
                SetVisibleRecursive(c, true);
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(5, rects.Count);
        for (int i = 0; i < 5; i++)
        {
            Assert.AreEqual(i, rects.First(r => r.Name == $"deepPanel{i}").Depth);
        }
    }

    private static void SetVisibleRecursive(Control ctrl, bool value)
    {
        ctrl.Visible = value;
        foreach (Control c in ctrl.Controls)
            SetVisibleRecursive(c, value);
    }

    [TestMethod]
    public void Walk_ControlsWithoutName_FallbackToTypeName()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            form.Controls.Add(new Button { Name = "" });
            form.Controls.Add(new Label { Name = null! });
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(2, rects.Count);
        Assert.IsTrue(rects.Any(r => r.Name == "Button"));
        Assert.IsTrue(rects.Any(r => r.Name == "Label"));
    }

    [TestMethod]
    public void Walk_SiblingControlsAtSameDepth_AllCaptured()
    {
        var rects = RunInStaThread(() =>
        {
            using var form = new Form();
            using var parent = new Panel { Name = "siblingParent" };
            parent.Controls.Add(new Button { Name = "sibling1" });
            parent.Controls.Add(new Button { Name = "sibling2" });
            parent.Controls.Add(new Button { Name = "sibling3" });
            form.Controls.Add(parent);
            form.Show();
            form.CreateControl();
            return ControlWalker.Walk(form);
        });
        Assert.AreEqual(4, rects.Count);
        var btns = rects.Where(r => r.Type == "Button").ToList();
        Assert.AreEqual(3, btns.Count);
        Assert.IsTrue(btns.All(b => b.Depth == 1));
    }
}
