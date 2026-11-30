using System.Drawing;
using System.Windows.Forms;

namespace Wtf.DesktopUiAudit.Samples.DemoApp;

/// <summary>
/// Demo form with deliberately broken UX conventions for testing the UX00x rules.
/// Geometry is kept clean so the UX findings stand out:
///   - UX001: btnOne/btnTwo share TabIndex 0
///   - UX002: btnOne "&Save" and chkShow "&Show" (Alt+S twice)
///   - UX003: txtNoTab is a visible input with TabStop=false
///   - UX004: OK/Cancel buttons but AcceptButton/CancelButton never set
///   - UX005: Cancel sits left of OK, group not at the right edge
///   - UX006: txtFar (Arial) among default-font TextBox siblings
///   - UX007: btnLoud 14 pt among 9 pt interactive siblings
///   - UX008: grpEmpty is a 120x100 GroupBox with no children
///   - UX009: lblFar is ~230 px from txtFar
/// </summary>
public class UxBrokenForm : Form
{
    public UxBrokenForm()
    {
        Text = "Broken Demo — UX Conventions";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        ClientSize = new Size(460, 420);

        // UX001 (dup TabIndex) + UX002 (Alt+S shared with chkShow)
        var btnOne = new Button { Name = "btnOne", Text = "&Save", Left = 10, Top = 20, Width = 100, Height = 26, TabIndex = 0 };
        var btnTwo = new Button { Name = "btnTwo", Text = "Load", Left = 120, Top = 20, Width = 100, Height = 26, TabIndex = 0 };
        var chkShow = new CheckBox { Name = "chkShow", Text = "&Show", Left = 240, Top = 22, Width = 100, Height = 24 };
        Controls.Add(btnOne);
        Controls.Add(btnTwo);
        Controls.Add(chkShow);

        // UX003 (input out of the tab chain)
        var txtNoTab = new TextBox { Name = "txtNoTab", Left = 10, Top = 60, Width = 150, TabStop = false };
        Controls.Add(txtNoTab);

        // UX008 (frame with nothing in it)
        var grpEmpty = new GroupBox { Name = "grpEmpty", Text = "Options", Left = 180, Top = 60, Width = 120, Height = 100 };
        Controls.Add(grpEmpty);

        // UX006 (minority font family) + UX009 (label stranded far away)
        var txtA = new TextBox { Name = "txtA", Left = 10, Top = 130, Width = 150 };
        var txtB = new TextBox { Name = "txtB", Left = 10, Top = 160, Width = 150 };
        var lblFar = new Label { Name = "lblFar", Text = "Name:", Left = 10, Top = 220, Width = 60, Height = 20 };
        var txtFar = new TextBox { Name = "txtFar", Left = 300, Top = 218, Width = 140, Font = new Font("Arial", 9f) };
        Controls.Add(txtA);
        Controls.Add(txtB);
        Controls.Add(lblFar);
        Controls.Add(txtFar);

        // UX007 (keg outlier among 9 pt interactive siblings)
        var btnLoud = new Button { Name = "btnLoud", Text = "SHOUT", Left = 10, Top = 280, Width = 120, Height = 30, Font = new Font("Arial", 14f) };
        Controls.Add(btnLoud);

        // UX004 (no AcceptButton/CancelButton set) + UX005 (Cancel left of OK, group off the right edge)
        var btnBottomCancel = new Button { Name = "btnBottomCancel", Text = "&Cancel", Left = 10, Top = 380, Width = 80, Height = 26 };
        var btnBottomOk = new Button { Name = "btnBottomOk", Text = "OK", Left = 100, Top = 380, Width = 80, Height = 26 };
        Controls.Add(btnBottomCancel);
        Controls.Add(btnBottomOk);
    }
}
