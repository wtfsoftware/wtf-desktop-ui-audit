using System.Drawing;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Wtf.DesktopUiAudit.Tests.TestFixture;

namespace Wtf.DesktopUiAudit.Tests;

[TestClass]
public class RenderOptionsTests
{
    [TestMethod]
    public void PseudoText_Empty_StaysEmpty()
    {
        Assert.AreEqual("", RenderOptions.PseudoText(""));
        Assert.AreEqual(null!, RenderOptions.PseudoText(null!));
    }

    [TestMethod]
    public void PseudoText_Grows_AndKeepsOriginal()
    {
        var original = "Save";
        var pseudo = RenderOptions.PseudoText(original);
        Assert.IsTrue(pseudo.StartsWith("[") && pseudo.EndsWith("]"), pseudo);
        Assert.IsTrue(pseudo.Contains(original), pseudo);
        Assert.IsTrue(pseudo.Length >= original.Length * 1.3, $"expected >= {original.Length * 1.3}, got {pseudo.Length}");
    }

    [TestMethod]
    public void ApplyTo_FontScale_ScalesExplicitAndInheritedOnce()
    {
        using var form = new Form { Font = new Font("Segoe UI", 8f) };
        using var explicitLabel = new Label { Font = new Font("Segoe UI", 10f), Text = "x" };
        form.Controls.Add(explicitLabel);
        using var inheritedLabel = new Label { Text = "y" };
        form.Controls.Add(inheritedLabel);

        new RenderOptions { FontScale = 1.5f }.ApplyTo(form);

        Assert.AreEqual(12f, form.Font.Size, 0.01f);
        Assert.AreEqual(15f, explicitLabel.Font.Size, 0.01f);
        // Inherited font must scale once (12), not twice off the already-scaled parent.
        Assert.AreEqual(12f, inheritedLabel.Font.Size, 0.01f);
    }

    [TestMethod]
    public void ApplyTo_PseudoLocale_InflatesNonEmptyTexts()
    {
        using var form = new Form { Text = "Form" };
        using var label = new Label { Text = "Name" };
        using var empty = new Panel { Text = "" };
        form.Controls.Add(label);
        form.Controls.Add(empty);

        new RenderOptions { PseudoLocale = true }.ApplyTo(form);

        Assert.AreEqual(RenderOptions.PseudoText("Form"), form.Text);
        Assert.AreEqual(RenderOptions.PseudoText("Name"), label.Text);
        Assert.AreEqual("", empty.Text);
    }

    [TestMethod]
    public void ApplyTo_Rtl_CascadesToChildren()
    {
        using var form = new Form();
        using var label = new Label();
        form.Controls.Add(label);

        new RenderOptions { RightToLeft = true }.ApplyTo(form);

        Assert.AreEqual(RightToLeft.Yes, form.RightToLeft);
        Assert.AreEqual(RightToLeft.Yes, label.RightToLeft);
    }

    [TestMethod]
    public void Check_WithContextLabel_TagsAllRuleIds()
    {
        var report = LayoutChecker.Check(new BrokenFormForTests(),
            options: new RenderOptions { ContextLabel = "dpi=120;fs=1.5" });
        Assert.IsTrue(report.Issues.Count > 0, "fixture must produce issues to prove tagging");
        Assert.IsTrue(report.Issues.All(i => i.RuleId.EndsWith("@dpi=120;fs=1.5")),
            string.Join(", ", report.Issues.Select(i => i.RuleId)));
    }

    [TestMethod]
    public void Check_WithoutOptions_KeepsPlainRuleIds()
    {
        var report = LayoutChecker.Check(new BrokenFormForTests());
        Assert.IsTrue(report.Issues.All(i => !i.RuleId.Contains('@')));
    }

    [TestMethod]
    public void Check_FontScaleVariant_StillDetectsBrokenForm()
    {
        var report = LayoutChecker.Check(new BrokenFormForTests(),
            options: new RenderOptions { FontScale = 1.25f, ContextLabel = "dpi=120;fs=1" });
        Assert.IsTrue(report.Issues.Count > 0);
    }

    // --- Tab traversal (default, no flag) ---

    [TestMethod]
    public void Check_ByDefault_FindsOverlapOnInactiveTab()
    {
        var report = LayoutChecker.Check(new TabbedFormForTests());

        Assert.IsTrue(report.Issues.Any(i => i.ControlName is "tbtnSave" or "tbtnCancel"),
            $"checker must see all tabs by default, got: {string.Join(", ", report.Issues.Select(i => i.RuleId + "/" + i.ControlName))}");
    }

    [TestMethod]
    public void Check_ByDefault_ReportsControlsFromEveryTab()
    {
        var report = LayoutChecker.Check(new TabbedFormForTests());

        Assert.IsTrue(report.Controls.Any(c => c.Name == "tbtnSave"), "inactive-page controls must be in the snapshot");
        Assert.IsTrue(report.Controls.Any(c => c.Name == "tcleanInfo"), "active-page controls must stay in the snapshot");
    }

    [TestMethod]
    public void Check_ByDefault_FindsOverlapOnNestedInactiveTab()
    {
        var report = LayoutChecker.Check(new NestedTabbedFormForTests());

        Assert.IsTrue(report.Issues.Any(i => i.ControlName is "nbtnA" or "nbtnB"),
            "inner tab page under an unselected outer page must be realized too");
    }
}
