using System.Windows.Forms;

namespace WinFormsLayoutInspector.Tests.TestFixture;

/// <summary>
/// Form designed to trigger A11y rules violations.
/// </summary>
public partial class A11yBrokenForm : Form
{
    public A11yBrokenForm()
    {
        Text = "A11y Broken Form";
        Size = new System.Drawing.Size(600, 400);

        // A11y002: No AccessibleName, no Text
        var unnamedButton = new Button
        {
            Name = "unnamedButton",
            Left = 10,
            Top = 10,
            Width = 100,
            Height = 30,
        };

        // A11y005: TextBox without label
        var inputBox = new TextBox
        {
            Name = "txtEmail",
            Left = 10,
            Top = 50,
            Width = 200,
            Height = 25,
        };

        // A11y009: Disabled control with TabStop=true
        var disabledWithTab = new Button
        {
            Name = "disabledBtn",
            Enabled = false,
            TabStop = true,
            Left = 10,
            Top = 90,
            Width = 100,
            Height = 30,
            Text = "Disabled",
        };

        // A11y006: Small font
        var tinyLabel = new Label
        {
            Name = "tinyLabel",
            Text = "Tiny text",
            Left = 10,
            Top = 130,
            Width = 150,
            Height = 20,
            Font = new System.Drawing.Font("Arial", 7f),
        };

        // A11y004: Small interactive target (< 24x24)
        var tinyTarget = new Button
        {
            Name = "tinyTarget",
            Left = 10,
            Top = 160,
            Width = 15,
            Height = 15,
            Text = "X",
        };

        // A11y008: Container without accessible name
        var unnamedPanel = new Panel
        {
            Name = "unnamedPanel",
            Left = 250,
            Top = 10,
            Width = 300,
            Height = 300,
        };

        Controls.Add(unnamedButton);
        Controls.Add(inputBox);
        Controls.Add(disabledWithTab);
        Controls.Add(tinyLabel);
        Controls.Add(tinyTarget);
        Controls.Add(unnamedPanel);
    }
}

/// <summary>
/// Form with properly configured accessibility attributes.
/// </summary>
public partial class A11yGoodForm : Form
{
    public A11yGoodForm()
    {
        Text = "A11y Good Form";
        Size = new System.Drawing.Size(600, 400);

        // A11y002: Has AccessibleName
        var namedButton = new Button
        {
            Name = "submitBtn",
            AccessibleName = "Submit Form",
            Left = 10,
            Top = 10,
            Width = 100,
            Height = 35,
            Text = "Submit",
        };

        // A11y005: TextBox with associated Label via naming convention
        var lblName = new Label
        {
            Name = "lblName",
            Text = "Name:",
            Left = 10,
            Top = 55,
            Width = 60,
            Height = 20,
        };

        var txtName = new TextBox
        {
            Name = "txtName",
            AccessibleName = "Enter your name",
            Left = 80,
            Top = 50,
            Width = 200,
            Height = 25,
        };

        // A11y009: Disabled controls don't have TabStop
        var disabledBtn = new Button
        {
            Name = "disabledBtn",
            Enabled = false,
            TabStop = false,
            Left = 10,
            Top = 90,
            Width = 100,
            Height = 30,
            Text = "Disabled",
        };

        // A11y006: Adequate font size
        var normalLabel = new Label
        {
            Name = "normalLabel",
            Text = "Normal text",
            Left = 10,
            Top = 130,
            Width = 150,
            Height = 20,
            Font = new System.Drawing.Font("Arial", 10f),
        };

        // A11y004: Adequate interactive target (>= 24x24)
        var normalTarget = new CheckBox
        {
            Name = "agreeCheck",
            Text = "I agree",
            Left = 10,
            Top = 160,
            Width = 120,
            Height = 25,
        };

        // A11y008: Container with accessible name
        var namedPanel = new Panel
        {
            Name = "inputPanel",
            AccessibleName = "Input Section",
            Left = 300,
            Top = 10,
            Width = 280,
            Height = 300,
        };

        Controls.Add(namedButton);
        Controls.Add(lblName);
        Controls.Add(txtName);
        Controls.Add(disabledBtn);
        Controls.Add(normalLabel);
        Controls.Add(normalTarget);
        Controls.Add(namedPanel);
    }
}




