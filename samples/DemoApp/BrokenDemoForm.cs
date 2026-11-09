using System.Drawing;
using System.Windows.Forms;

namespace WinFormsLayoutInspector.Samples.DemoApp;

/// <summary>
/// Demo form with deliberately broken layout for testing the inspector.
/// This demonstrates all the patterns the tool detects:
///   - WFL001: Width = parent.Width - X (unparented sizing)
///   - WFL002: AutoSize + Width conflict
///   - WFL004: Fixed Width in TopDown FlowLayoutPanel
/// </summary>
public partial class BrokenDemoForm : Form
{
    public BrokenDemoForm()
    {
        Text = "Broken Demo — Layout Issues";
        Size = new Size(600, 400);

        // Bug WFL001: reading parent.Width when parent is 0
        var badPanel = new Panel
        {
            Width = 500, // parent.Width is 0 at construction
            Dock = DockStyle.Fill,
            AutoSize = true, // Bug WFL002: AutoSize + fixed Width
            BackColor = Color.LightYellow
        };

        // Bug WFL004: Fixed width in TopDown FlowLayoutPanel
        var flow = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            FlowDirection = FlowDirection.TopDown,
            Height = 200,
            AutoSize = true
        };

        // These buttons have fixed Width inside a TopDown FlowLayoutPanel — ignored
        var btn1 = new Button { Text = "Button 1", Width = 200, AutoSize = true };
        var btn2 = new Button { Text = "Button 2", Width = 150, AutoSize = true };
        var btn3 = new Button { Text = "Button 3", Width = 180, AutoSize = true };

        flow.Controls.Add(btn1);
        flow.Controls.Add(btn2);
        flow.Controls.Add(btn3);

        // Bug: Dock=Fill inside Dock=Fill (nested)
        var innerPanel = new Panel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            BackColor = Color.LightCoral
        };

        var label = new Label
        {
            Text = "This label has AutoSize=true but Width=-20 (from unparented sizing)",
            AutoSize = true
        };

        innerPanel.Controls.Add(label);
        badPanel.Controls.Add(flow);
        badPanel.Controls.Add(innerPanel);

        Controls.Add(badPanel);
    }
}
