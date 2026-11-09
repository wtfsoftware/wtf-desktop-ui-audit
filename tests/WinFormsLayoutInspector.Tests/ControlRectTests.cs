using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Drawing;
using System.Windows.Forms;
using WinFormsLayoutInspector;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// Unit tests for ControlRect — constructor immutability, default values, all properties.
/// </summary>
[TestClass]
public class ControlRectTests
{
    [TestMethod]
    public void ControlRect_AllProperties_SetCorrectly()
    {
        var rect = new ControlRect(
            name: "btnSubmit",
            type: "Button",
            bounds: new Rectangle(10, 20, 100, 40),
            location: new Point(10, 20),
            size: new Size(100, 40),
            dock: DockStyle.Top,
            anchor: AnchorStyles.Left | AnchorStyles.Top,
            autoSize: true,
            padding: new Padding(5),
            marginLeft: 2,
            marginTop: 3,
            marginRight: 4,
            marginBottom: 5,
            visible: true,
            enabled: true,
            parentName: "form1",
            parentType: "Form",
            depth: 1,
            text: "Click me",
            fontSize: 12.5f,
            accessibleName: "Submit button",
            accessibleDescription: "Submits the form",
            tabStop: true
        );

        Assert.AreEqual("btnSubmit", rect.Name);
        Assert.AreEqual("Button", rect.Type);
        Assert.AreEqual(10, rect.Bounds.X);
        Assert.AreEqual(20, rect.Bounds.Y);
        Assert.AreEqual(100, rect.Bounds.Width);
        Assert.AreEqual(40, rect.Bounds.Height);
        Assert.AreEqual(10, rect.Location.X);
        Assert.AreEqual(20, rect.Location.Y);
        Assert.AreEqual(100, rect.Size.Width);
        Assert.AreEqual(40, rect.Size.Height);
        Assert.AreEqual(DockStyle.Top, rect.Dock);
        Assert.AreEqual(AnchorStyles.Left | AnchorStyles.Top, rect.Anchor);
        Assert.IsTrue(rect.AutoSize);
        Assert.AreEqual(5, rect.Padding.Left);
        Assert.AreEqual(2, rect.MarginLeft);
        Assert.AreEqual(3, rect.MarginTop);
        Assert.AreEqual(4, rect.MarginRight);
        Assert.AreEqual(5, rect.MarginBottom);
        Assert.IsTrue(rect.Visible);
        Assert.IsTrue(rect.Enabled);
        Assert.AreEqual("form1", rect.ParentName);
        Assert.AreEqual("Form", rect.ParentType);
        Assert.AreEqual(1, rect.Depth);
        Assert.AreEqual("Click me", rect.Text);
        Assert.AreEqual(12.5f, rect.FontSize);
        Assert.AreEqual("Submit button", rect.AccessibleName);
        Assert.AreEqual("Submits the form", rect.AccessibleDescription);
        Assert.IsTrue(rect.TabStop);
    }

    [TestMethod]
    public void ControlRect_DefaultOptionalValues()
    {
        var rect = new ControlRect(
            name: "btn1",
            type: "Button",
            bounds: Rectangle.Empty,
            location: Point.Empty,
            size: Size.Empty,
            dock: DockStyle.None,
            anchor: AnchorStyles.None,
            autoSize: false,
            padding: Padding.Empty,
            marginLeft: 0,
            marginTop: 0,
            marginRight: 0,
            marginBottom: 0,
            visible: true,
            enabled: true,
            parentName: null,
            parentType: null,
            depth: 0
        );

        Assert.IsNull(rect.ParentName);
        Assert.IsNull(rect.ParentType);
        Assert.IsNull(rect.Text);
        Assert.AreEqual(0f, rect.FontSize);
        Assert.IsNull(rect.AccessibleName);
        Assert.IsNull(rect.AccessibleDescription);
        Assert.IsTrue(rect.TabStop);
        Assert.AreEqual(0, rect.Depth);
        Assert.IsFalse(rect.AutoSize);
        Assert.AreEqual(DockStyle.None, rect.Dock);
        Assert.AreEqual(AnchorStyles.None, rect.Anchor);
    }

    [TestMethod]
    public void ControlRect_Text_NullByDefault()
    {
        var rect = new ControlRect("btn", "Button", Rectangle.Empty, Point.Empty, Size.Empty,
            DockStyle.None, AnchorStyles.None, false, Padding.Empty,
            0, 0, 0, 0, true, true, null, null, 0);
        Assert.IsNull(rect.Text);
    }

    [TestMethod]
    public void ControlRect_FZeroByDefault()
    {
        var rect = new ControlRect("btn", "Button", Rectangle.Empty, Point.Empty, Size.Empty,
            DockStyle.None, AnchorStyles.None, false, Padding.Empty,
            0, 0, 0, 0, true, true, null, null, 0);
        Assert.AreEqual(0f, rect.FontSize);
    }

    [TestMethod]
    public void ControlRect_TabStopTrueByDefault()
    {
        var rect = new ControlRect("btn", "Button", Rectangle.Empty, Point.Empty, Size.Empty,
            DockStyle.None, AnchorStyles.None, false, Padding.Empty,
            0, 0, 0, 0, true, true, null, null, 0);
        Assert.IsTrue(rect.TabStop);
    }

    [TestMethod]
    public void ControlRect_AllProperties_GetOnly()
    {
        var rect = new ControlRect("btn", "Button", Rectangle.Empty, Point.Empty, Size.Empty,
            DockStyle.None, AnchorStyles.None, false, Padding.Empty,
            0, 0, 0, 0, true, true, null, null, 0);

        // All properties should be read-only (get-only setters)
        // This test verifies the properties are accessible and of correct type
        string p0 = rect.Name;
        string p1 = rect.Type;
        Rectangle p2 = rect.Bounds;
        Point p3 = rect.Location;
        Size p4 = rect.Size;
        DockStyle p5 = rect.Dock;
        AnchorStyles p6 = rect.Anchor;
        bool p7 = rect.AutoSize;
        Padding p8 = rect.Padding;
        bool p9 = rect.Visible;
        bool p10 = rect.Enabled;
        string? p11 = rect.ParentName;
        string? p12 = rect.ParentType;
        int p13 = rect.Depth;
        int p14 = rect.MarginLeft;
        int p15 = rect.MarginTop;
        int p16 = rect.MarginRight;
        int p17 = rect.MarginBottom;
        string? p18 = rect.Text;
        float p19 = rect.FontSize;
        string? p20 = rect.AccessibleName;
        string? p21 = rect.AccessibleDescription;
        bool p22 = rect.TabStop;
    }

    [TestMethod]
    public void ControlRect_EmptyBounds()
    {
        var rect = new ControlRect("empty", "Panel", Rectangle.Empty, Point.Empty, Size.Empty,
            DockStyle.None, AnchorStyles.None, false, Padding.Empty,
            0, 0, 0, 0, true, true, null, null, 0);
        Assert.AreEqual(Rectangle.Empty, rect.Bounds);
        Assert.AreEqual(0, rect.Bounds.Width);
        Assert.AreEqual(0, rect.Bounds.Height);
    }

    [TestMethod]
    public void ControlRect_FullSizeControl()
    {
        var rect = new ControlRect(
            name: "panel1",
            type: "Panel",
            bounds: new Rectangle(0, 0, 1920, 1080),
            location: new Point(0, 0),
            size: new Size(1920, 1080),
            dock: DockStyle.Fill,
            anchor: AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom,
            autoSize: false,
            padding: Padding.Empty,
            marginLeft: 0,
            marginTop: 0,
            marginRight: 0,
            marginBottom: 0,
            visible: true,
            enabled: true,
            parentName: null,
            parentType: "Form",
            depth: 0,
            text: null,
            fontSize: 0f,
            accessibleName: null,
            accessibleDescription: null,
            tabStop: true
        );

        Assert.AreEqual(DockStyle.Fill, rect.Dock);
        Assert.AreEqual(AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom, rect.Anchor);
        Assert.AreEqual(1920, rect.Size.Width);
        Assert.AreEqual(1080, rect.Size.Height);
    }

    [TestMethod]
    public void ControlRect_NestedControl()
    {
        var rect = new ControlRect(
            name: "btnInsidePanel",
            type: "Button",
            bounds: new Rectangle(10, 10, 50, 20),
            location: new Point(10, 10),
            size: new Size(50, 20),
            dock: DockStyle.None,
            anchor: AnchorStyles.None,
            autoSize: false,
            padding: Padding.Empty,
            marginLeft: 0,
            marginTop: 0,
            marginRight: 0,
            marginBottom: 0,
            visible: true,
            enabled: true,
            parentName: "panel1",
            parentType: "Panel",
            depth: 2
        );

        Assert.AreEqual("panel1", rect.ParentName);
        Assert.AreEqual("Panel", rect.ParentType);
        Assert.AreEqual(2, rect.Depth);
    }
}
