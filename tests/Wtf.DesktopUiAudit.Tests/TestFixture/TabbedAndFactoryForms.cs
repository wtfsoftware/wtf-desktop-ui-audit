using System.Windows.Forms;

namespace Wtf.DesktopUiAudit.Tests.TestFixture;

/// <summary>Two-tab form: the active page is clean, the INACTIVE page hides an overlap
/// that only materializes when the page is selected (the checker's default tab walk).
/// Second-tab buttons are wide enough to overlap at the 300x200 client size.</summary>
public class TabbedFormForTests : Form
{
    public TabbedFormForTests()
    {
        ClientSize = new System.Drawing.Size(300, 200);
        var tabs = new TabControl { Name = "tabs", Dock = DockStyle.Fill };
        var clean = new TabPage("General") { Name = "tabGeneral" };
        var broken = new TabPage("Advanced") { Name = "tabOverflow" };

        clean.Controls.Add(new Label { Name = "tcleanInfo", Text = "General settings", Location = new System.Drawing.Point(10, 10), AutoSize = true });
        broken.Controls.Add(new Button { Name = "tbtnSave", Text = "Save", Location = new System.Drawing.Point(10, 10), Size = new System.Drawing.Size(120, 30) });
        broken.Controls.Add(new Button { Name = "tbtnCancel", Text = "Cancel", Location = new System.Drawing.Point(100, 10), Size = new System.Drawing.Size(120, 30) }); // overlaps tbtnSave

        tabs.TabPages.Add(clean);
        tabs.TabPages.Add(broken);
        Controls.Add(tabs);
    }
}

/// <summary>Outer page 2 (unselected) hosts an inner TabControl whose page 2 (unselected)
/// hides an overlap — only a recursive select-and-walk realizes it.</summary>
public class NestedTabbedFormForTests : Form
{
    public NestedTabbedFormForTests()
    {
        ClientSize = new System.Drawing.Size(300, 200);
        var outer = new TabControl { Name = "outer", Dock = DockStyle.Fill };
        var outer1 = new TabPage("One") { Name = "o1" };
        var outer2 = new TabPage("Two") { Name = "o2" };

        var inner = new TabControl { Name = "inner", Dock = DockStyle.Fill };
        var inner1 = new TabPage("A") { Name = "i1" };
        var inner2 = new TabPage("B") { Name = "i2" };
        inner2.Controls.Add(new Button { Name = "nbtnA", Text = "A", Location = new System.Drawing.Point(10, 10), Size = new System.Drawing.Size(120, 30) });
        inner2.Controls.Add(new Button { Name = "nbtnB", Text = "B", Location = new System.Drawing.Point(100, 10), Size = new System.Drawing.Size(120, 30) }); // overlaps nbtnA
        inner.TabPages.Add(inner1);
        inner.TabPages.Add(inner2);
        outer2.Controls.Add(inner);

        outer.TabPages.Add(outer1);
        outer.TabPages.Add(outer2);
        Controls.Add(outer);
    }
}

/// <summary>Form whose only usable constructor takes a dependency; the checker must
/// build it through the public static CreateForLayoutCheck() convention.</summary>
public class FactoryOnlyFormForTests : Form
{
    public FactoryOnlyFormForTests(object dependency)
    {
        _ = dependency ?? throw new ArgumentNullException(nameof(dependency));
        ClientSize = new System.Drawing.Size(200, 100);
        Controls.Add(new Button { Name = "fbtnA", Text = "A", Location = new System.Drawing.Point(0, 0), Size = new System.Drawing.Size(100, 40) });
        Controls.Add(new Button { Name = "fbtnB", Text = "B", Location = new System.Drawing.Point(50, 0), Size = new System.Drawing.Size(100, 40) }); // overlaps fbtnA
    }

    public static Form CreateForLayoutCheck() => new FactoryOnlyFormForTests("stub-dep");
}

/// <summary>No parameterless constructor and no factory — the CLI must skip it with a
/// one-line hint instead of a stack trace.</summary>
public class UncustomableFormForTests : Form
{
    public UncustomableFormForTests(object dependency) => _ = dependency;
}
