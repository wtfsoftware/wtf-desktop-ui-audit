using System.Windows.Forms;

namespace WinFormsLayoutInspector.Tests.TestFixture;

public partial class GoodForm : Form
{
    public GoodForm()
    {
        Text = "Good Form";
        Size = new System.Drawing.Size(600, 400);

        var panel = new Panel
        {
            Name = "panel",
            AccessibleName = "Main content",
            Dock = DockStyle.Fill,
            BackColor = System.Drawing.Color.LightBlue
        };

        var label = new Label
        {
            Text = "Hello",
            Dock = DockStyle.Top,
            Height = 50,
            AutoSize = false
        };

        var button = new Button
        {
            Text = "Click me",
            Dock = DockStyle.Bottom,
            Height = 40
        };

        var flow = new FlowLayoutPanel
        {
            Name = "flow",
            AccessibleName = "Actions",
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown
        };

        var btn1 = new Button { Text = "Button 1", Height = 30 };
        var btn2 = new Button { Text = "Button 2", Height = 30 };
        flow.Controls.Add(btn1);
        flow.Controls.Add(btn2);

        panel.Controls.Add(label);
        panel.Controls.Add(flow);
        panel.Controls.Add(button);

        Controls.Add(panel);
    }
}



