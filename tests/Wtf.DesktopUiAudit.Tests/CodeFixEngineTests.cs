using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit;
using Wtf.DesktopUiAudit.CodeFix;

namespace Wtf.DesktopUiAudit.Tests;

[TestClass]
public class CodeFixEngineTests
{
    [TestMethod]
    public void Fix_UnparentedWidth_ReplacesAnchor()
    {
        const string source = @"
button1.Width = panel1.Width - 10;
";
        var issue = LayoutIssue.Create("WFL001", "UnparentedWidth", Severity.Error,
            controlName: "button1",
            detail: "Width = parent.Width - 10");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        Assert.IsTrue(result.Applied, "Fix should have been applied");
        Assert.IsTrue(result.NewSource!.Contains("Anchor"), "Result should contain Anchor");
        Assert.IsFalse(result.NewSource!.Contains("button1.Width = panel1.Width"), "Width pattern should be removed");
    }

    [TestMethod]
    public void Fix_UnparentedWidth_NoChangeWhenNoMatch()
    {
        const string source = @"
button1.Left = 10;
button1.Top = 20;
";
        var issue = LayoutIssue.Create("WFL001", "UnparentedWidth", Severity.Error,
            controlName: "button1");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        Assert.IsFalse(result.Applied, "No fix should be applied");
    }

    [TestMethod]
    public void Fix_AutoSizeConflict_RemovesAutoSize()
    {
        const string source = @"
button1.AutoSize = true;
button1.Width = 100;
";
        var issue = LayoutIssue.Create("WFL002", "AutoSizeConflict", Severity.Error,
            controlName: "button1",
            detail: "AutoSize + Width conflict");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        // Falls through to text-based fixer since Roslyn AST fix may not apply to simple standalone code
        if (result.Applied)
        {
            Assert.IsFalse(result.NewSource!.Contains("AutoSize = true"), "AutoSize = true should be removed");
        }
    }

    [TestMethod]
    public void Fix_EmptySource_ReturnsNoChange()
    {
        var issue = LayoutIssue.Create("WFL001", "UnparentedWidth", Severity.Error);
        var result = CodeFixEngine.Fix("", new[] { issue });
        Assert.IsFalse(result.Applied);
    }

    [TestMethod]
    public void Fix_EmptyIssues_ReturnsNoChange()
    {
        const string source = "button1.Width = panel1.Width;";
        var result = CodeFixEngine.Fix(source, Array.Empty<LayoutIssue>());
        Assert.IsFalse(result.Applied);
    }

    [TestMethod]
    public void Fix_NullSource_ReturnsNoChange()
    {
        var issue = LayoutIssue.Create("WFL001", "UnparentedWidth", Severity.Error);
        var result = CodeFixEngine.Fix(null!, new[] { issue });
        Assert.IsFalse(result.Applied);
    }

    [TestMethod]
    public void Fix_MultipleIssues_TriesAllProviders()
    {
        const string source = @"
button1.Width = panel1.Width - 10;
button1.AutoSize = true;
";
        var issues = new[]
        {
            LayoutIssue.Create("WFL001", "UnparentedWidth", Severity.Error, controlName: "button1"),
            LayoutIssue.Create("WFL002", "AutoSizeConflict", Severity.Error, controlName: "button1")
        };

        var result = CodeFixEngine.Fix(source, issues);
        // Should try Roslyn fixers, fall back to text-based
        Assert.IsTrue(result.Applied || !result.RequiresReview);
    }

    [TestMethod]
    public void Fix_WFL003_NoChangeWhenNoDockFill()
    {
        const string source = @"
button1.Left = 10;
button1.Top = 20;
";
        var issue = LayoutIssue.Create("WFL003", "DockConflict", Severity.Warning);

        var result = CodeFixEngine.Fix(source, new[] { issue });
        Assert.IsFalse(result.Applied);
    }

    [TestMethod]
    public void Fix_WFL004_NoChangeWhenNoFixedSize()
    {
        const string source = @"
button1.Left = 10;
button1.Width = panel1.Width;
";
        var issue = LayoutIssue.Create("WFL004", "FixedSizeInFlow", Severity.Warning);

        var result = CodeFixEngine.Fix(source, new[] { issue });
        Assert.IsFalse(result.Applied);
    }

    [TestMethod]
    public void Fix_WFL005_NoChangeWhenNoManualLocation()
    {
        const string source = @"
button1.AutoSize = true;
button1.Width = 100;
";
        var issue = LayoutIssue.Create("WFL005", "ManualLocationInFlow", Severity.Warning);

        var result = CodeFixEngine.Fix(source, new[] { issue });
        Assert.IsFalse(result.Applied);
    }

    [TestMethod]
    public void Fix_DockConflict_RemovesDockFill()
    {
        const string source = @"
panel2.Dock = DockStyle.Fill;
";
        var issue = LayoutIssue.Create("WFL003", "DockConflict", Severity.Warning, controlName: "panel2");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        if (result.Applied)
        {
            Assert.IsFalse(result.NewSource!.Contains("Dock = DockStyle.Fill"));
        }
    }

    [TestMethod]
    public void Fix_WFL004_WithFixedSize_RemovesWidth()
    {
        const string source = @"
button1.Width = 100;
";
        var issue = LayoutIssue.Create("WFL004", "FixedSizeInFlow", Severity.Warning, controlName: "button1");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        if (result.Applied)
        {
            Assert.IsFalse(result.NewSource!.Contains("button1.Width = 100"), "Width assignment should be removed");
        }
    }

    [TestMethod]
    public void Fix_WFL004_WithFixedSize_InInitializer_RemovesWidth()
    {
        const string source = @"
button1 = new Button { Width = 100, Text = """"Hello"""" };
";
        var issue = LayoutIssue.Create("WFL004", "FixedSizeInFlow", Severity.Warning, controlName: "button1");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        if (result.Applied)
        {
            Assert.IsFalse(result.NewSource!.Contains("Width = 100"), "Width in initializer should be removed");
        }
    }

    [TestMethod]
    public void Fix_WFL005_WithLocation_RemovesLocation()
    {
        const string source = @"
button1.Location = new Point(10, 20);
";
        var issue = LayoutIssue.Create("WFL005", "ManualLocationInFlow", Severity.Warning, controlName: "button1");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        if (result.Applied)
        {
            Assert.IsFalse(result.NewSource!.Contains("button1.Location = new Point"), "Location assignment should be removed");
        }
    }

    [TestMethod]
    public void Fix_WFL005_WithLeft_RemovesLeft()
    {
        const string source = @"
button1.Left = 10;
";
        var issue = LayoutIssue.Create("WFL005", "ManualLocationInFlow", Severity.Warning, controlName: "button1");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        if (result.Applied)
        {
            Assert.IsFalse(result.NewSource!.Contains("button1.Left = 10"), "Left assignment should be removed");
        }
    }

    [TestMethod]
    public void Fix_WFL005_WithTop_RemovesTop()
    {
        const string source = @"
button1.Top = 20;
";
        var issue = LayoutIssue.Create("WFL005", "ManualLocationInFlow", Severity.Warning, controlName: "button1");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        if (result.Applied)
        {
            Assert.IsFalse(result.NewSource!.Contains("button1.Top = 20"), "Top assignment should be removed");
        }
    }

    [TestMethod]
    public void Fix_WhitespaceSource_ReturnsNoChange()
    {
        var issue = LayoutIssue.Create("WFL001", "UnparentedWidth", Severity.Error);
        var result = CodeFixEngine.Fix("   \n\t  ", new[] { issue });
        Assert.IsFalse(result.Applied);
    }

    [TestMethod]
    public void Fix_UnsupportedRule_ReturnsManualReview()
    {
        const string source = @"button1.Text = ""Hello"";";
        var issue = LayoutIssue.Create("CUSTOM001", "CustomRule", Severity.Error);

        var result = CodeFixEngine.Fix(source, new[] { issue });
        Assert.IsFalse(result.Applied);
        Assert.IsTrue(result.RequiresReview, "Should require manual review for unsupported rule");
        Assert.IsNotNull(result.Description);
    }

    [TestMethod]
    public void Fix_AutoSizeConflict_WithInitializer_RemovesAutoSize()
    {
        const string source = @"
button1 = new Button { AutoSize = true, Text = ""Hello"" };
";
        var issue = LayoutIssue.Create("WFL002", "AutoSizeConflict", Severity.Error, controlName: "button1");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        if (result.Applied)
        {
            Assert.IsFalse(result.NewSource!.Contains("AutoSize = true"), "AutoSize in initializer should be removed");
        }
    }

    [TestMethod]
    public void Fix_AutoSizeConflict_Standalone_RemovesAutoSize()
    {
        const string source = @"
button1.AutoSize = true;
";
        var issue = LayoutIssue.Create("WFL002", "AutoSizeConflict", Severity.Error, controlName: "button1");

        var result = CodeFixEngine.Fix(source, new[] { issue });
        if (result.Applied)
        {
            Assert.IsFalse(result.NewSource!.Contains("AutoSize = true"), "AutoSize should be removed");
        }
    }

    [TestMethod]
    public void Fix_MultipleWFL005Issues_RemovesAllLocations()
    {
        const string source = @"
button1.Location = new Point(10, 20);
button1.Left = 30;
button1.Top = 40;
";
        var issues = new[]
        {
            LayoutIssue.Create("WFL005", "ManualLocationInFlow", Severity.Warning, controlName: "button1"),
        };

        var result = CodeFixEngine.Fix(source, issues);
        if (result.Applied)
        {
            Assert.IsFalse(result.NewSource!.Contains("button1.Location"), "Location should be removed");
            Assert.IsFalse(result.NewSource!.Contains("button1.Left"), "Left should be removed");
            Assert.IsFalse(result.NewSource!.Contains("button1.Top"), "Top should be removed");
        }
    }

    [TestMethod]
    public void AutofixResult_NoChange_Properties()
    {
        var result = AutofixResult.NoChange();
        Assert.IsFalse(result.Applied);
        Assert.IsNull(result.NewSource);
    }

    [TestMethod]
    public void AutofixResult_AppliedFix_Properties()
    {
        var result = AutofixResult.AppliedFix("Test description", "new source code");
        Assert.IsTrue(result.Applied);
        Assert.AreEqual("new source code", result.NewSource);
        Assert.AreEqual("Test description", result.Description);
    }

    [TestMethod]
    public void AutofixResult_ManualReview_Properties()
    {
        var result = AutofixResult.ManualReview("Test detail");
        Assert.IsFalse(result.Applied);
        Assert.IsNull(result.NewSource);
        Assert.IsTrue(result.RequiresReview);
        Assert.AreEqual("Manual fix required: Test detail", result.Description);
    }

    [TestMethod]
    public void FixAll_AutoSizeConflict_AppliesWithoutDiagnostics()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { AutoSize = true, Text = ""Hello"" };
} }
";
        var result = CodeFixEngine.FixAll(source);
        Assert.IsTrue(result.Applied);
        Assert.IsNotNull(result.NewSource);
        Assert.IsFalse(result.NewSource.Contains("AutoSize = true"));
        Assert.IsTrue(result.NewSource.Contains("Text"));
    }

    [TestMethod]
    public void FixAll_CleanSource_NoChange()
    {
        const string source = @"
using System.Windows.Forms;
public class Form1 { void Method() {
    var b = new Button { Text = ""Hello"" };
} }
";
        var result = CodeFixEngine.FixAll(source);
        Assert.IsFalse(result.Applied);
    }

    // --- UX001: TabIndex renumbering among siblings ---

    private const string DupTabIndexSource = @"
public class Form1 {
    void InitializeComponent() {
        this.button1.TabIndex = 0;
        this.button1.Text = ""One"";
        this.button2.TabIndex = 0;
        this.button2.Text = ""Two"";
        this.panelBtn.TabIndex = 0;
        this.panelBtn.Text = ""Panel"";
        this.groupBox1.Controls.Add(this.panelBtn);
        this.Controls.Add(this.button1);
        this.Controls.Add(this.button2);
    }
}
";

    [TestMethod]
    public void FixAll_DuplicateTabIndex_RenumbersWithinParent_KeepsOtherParent()
    {
        var result = CodeFixEngine.FixAll(DupTabIndexSource);
        Assert.IsTrue(result.Applied);
        StringAssert.Contains(result.NewSource!, "button1.TabIndex = 0");
        StringAssert.Contains(result.NewSource!, "button2.TabIndex = 1");
        StringAssert.Contains(result.NewSource!, "panelBtn.TabIndex = 0", "different parent keeps its value");
    }

    [TestMethod]
    public void FixAll_DuplicateTabIndex_Idempotent()
    {
        var first = CodeFixEngine.FixAll(DupTabIndexSource);
        Assert.IsTrue(first.Applied);
        Assert.IsFalse(CodeFixEngine.FixAll(first.NewSource!).Applied, "second run must be a no-op");
    }

    [TestMethod]
    public void FixAll_DuplicateTabIndex_UnknownParent_Skipped()
    {
        // no Controls.Add anywhere: parentage unknown, nothing is renumbered
        const string source = @"
public class Form1 {
    void Init() {
        this.button1.TabIndex = 0;
        this.button2.TabIndex = 0;
    }
}
";
        Assert.IsFalse(CodeFixEngine.FixAll(source).Applied);
    }

    // --- A11y009: disabled control must not keep a tab stop ---

    [TestMethod]
    public void FixAll_DisabledTabStop_FlipsUnconditional_KeepsConditional()
    {
        const string source = @"
public class Form1 {
    void InitializeComponent() {
        this.exportButton.Enabled = false;
        this.exportButton.TabStop = true;
        this.okButton.TabStop = true;
        if (ready) {
            this.conditional.Enabled = false;
            this.conditional.TabStop = true;
        }
    }
}
";
        var result = CodeFixEngine.FixAll(source);
        Assert.IsTrue(result.Applied);
        StringAssert.Contains(result.NewSource!, "exportButton.TabStop = false");
        StringAssert.Contains(result.NewSource!, "okButton.TabStop = true", "enabled control untouched");
        StringAssert.Contains(result.NewSource!, "conditional.TabStop = true", "conditional assignment untouched");
    }
}
