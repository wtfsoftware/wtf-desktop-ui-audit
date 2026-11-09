using System.Drawing;
using System.Windows.Forms;

namespace WinFormsLayoutInspector.Tests.TestFixture;

public partial class BrokenFormForTests : Form
{
    public BrokenFormForTests()
    {
        Text = "Broken Form";
        Size = new Size(600, 400);

        // L001: Overlapping controls
        var overlap1 = new Panel
        {
            Name = "overlap1",
            Left = 10,
            Top = 10,
            Width = 100,
            Height = 100,
            BackColor = Color.LightCoral
        };

        var overlap2 = new Panel
        {
            Name = "overlap2",
            Left = 50,
            Top = 50,
            Width = 100,
            Height = 100,
            BackColor = Color.LightBlue
        };

        // L002: Clipping
        var smallContainer = new Panel
        {
            Name = "smallContainer",
            Left = 200,
            Top = 10,
            Width = 80,
            Height = 80,
            BorderStyle = BorderStyle.FixedSingle
        };

        var clippedControl = new Button
        {
            Name = "clippedControl",
            Left = 60,
            Top = 60,
            Width = 50,
            Height = 30,
            Text = "Clipped"
        };

        // L003: Large gaps — only a few tiny controls on a big form
        var tinyLabel = new Label
        {
            Text = "Tiny",
            Left = 10,
            Top = 10,
            Width = 40,
            Height = 20
        };

        var tinyButton = new Button
        {
            Text = "Tiny Button",
            Left = 50,
            Top = 10,
            Width = 60,
            Height = 25
        };

        // L004: Scroll accessible issue
        var scrollPanel = new Panel
        {
            Name = "scrollPanel",
            Dock = DockStyle.Right,
            Width = 100,
            AutoScroll = true
        };

        var tallContent = new Panel
        {
            Dock = DockStyle.Top,
            Height = 450,
            BackColor = Color.LightYellow
        };
        scrollPanel.Controls.Add(tallContent);

        // L006 (AutoSizeCorrect): Control with zero/negative size
        var zeroSizePanel = new Panel
        {
            Name = "zeroSizePanel",
            Left = 10,
            Top = 350,
            Width = 0,
            Height = 0,
            BackColor = Color.LightPink
        };

        // L007 (MinimumSize): Tiny interactive control (below 24px threshold)
        var tinyInteractiveBtn = new Button
        {
            Name = "tinyInteractiveBtn",
            Left = 450,
            Top = 350,
            Width = 10,
            Height = 10,
            Text = "T"
        };

        // L006 (DockHierarchy): Dock hierarchy conflict (Fill + Top siblings)
        var dockFillPanel = new Panel
        {
            Name = "dockFillPanel",
            Left = 300,
            Top = 10,
            Width = 280,
            Height = 200,
            Dock = DockStyle.None
        };

        var fillChild = new Panel
        {
            Name = "fillChild",
            Dock = DockStyle.Fill,
            BackColor = Color.LightGreen
        };

        var fillChild2 = new Panel
        {
            Name = "fillChild2",
            Dock = DockStyle.Fill,
            BackColor = Color.LightCoral
        };

        var topChild = new Panel
        {
            Name = "topChild",
            Dock = DockStyle.Top,
            Height = 50,
            BackColor = Color.LightSalmon
        };

        dockFillPanel.Controls.Add(fillChild);
        dockFillPanel.Controls.Add(fillChild2);
        dockFillPanel.Controls.Add(topChild);

        Controls.Add(overlap1);
        Controls.Add(overlap2);
        Controls.Add(smallContainer);
        smallContainer.Controls.Add(clippedControl);
        Controls.Add(tinyLabel);
        Controls.Add(tinyButton);
        Controls.Add(scrollPanel);
        Controls.Add(zeroSizePanel);
        Controls.Add(tinyInteractiveBtn);
        Controls.Add(dockFillPanel);
    }
}



