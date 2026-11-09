using System.Windows.Forms;

namespace WinFormsLayoutInspector.Tests.TestFixture;

public partial class TlpForm : Form
{
    public TlpForm()
    {
        Text = "TableLayoutPanel Form";
        Size = new System.Drawing.Size(600, 400);

        var tlp = new TableLayoutPanel
        {
            Name = "mainTlp",
            Dock = DockStyle.Fill,
            ColumnCount = 2,
            RowCount = 2,
            BackColor = System.Drawing.Color.LightYellow,
        };
        tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        tlp.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 50));
        tlp.RowStyles.Add(new RowStyle(SizeType.Percent, 50));

        var label1 = new Label
        {
            Name = "label1",
            Text = "Very long label text",
            AutoSize = true,
            BackColor = System.Drawing.Color.Red
        };

        var label2 = new Label
        {
            Name = "label2",
            Text = "Another label",
            AutoSize = true,
            BackColor = System.Drawing.Color.Blue
        };

        tlp.Controls.Add(label1, 0, 0);
        tlp.Controls.Add(label2, 1, 0);

        Controls.Add(tlp);
    }
}



