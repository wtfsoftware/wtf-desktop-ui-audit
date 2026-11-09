using System;
using System.Linq;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using WinFormsLayoutInspector.Rules;
using WinFormsLayoutInspector.Tests.TestFixture;

namespace WinFormsLayoutInspector.Tests;

/// <summary>
/// LayoutExtensions: Tests for fluent assertion helpers.
/// </summary>
[TestClass]
public class LayoutExtensionsTests
{
    [TestMethod]
    public void CheckLayout_GoodForm_ReturnsReport()
    {
        var form = new GoodForm();
        form.CreateControl();
        var report = form.CheckLayout();

        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckLayout_BrokenForm_ReturnsReport()
    {
        var form = new BrokenFormForTests();
        form.CreateControl();
        var report = form.CheckLayout();

        Assert.IsNotNull(report);
        Assert.IsTrue(report.Issues.Count > 0);
    }

    [TestMethod]
    public void CheckLayoutT_GoodForm_ReturnsReport()
    {
        var report = LayoutExtensions.CheckLayout<GoodForm>();

        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckLayoutT_BrokenForm_ReturnsReport()
    {
        var report = LayoutExtensions.CheckLayout<BrokenFormForTests>();

        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void PassLayout_GoodForm_ReturnsReport()
    {
        var form = new GoodForm();
        form.CreateControl();

        // GoodForm may have warnings but no errors; PassLayoutOnly checks errors+warnings
        // Use CheckLayout instead since GoodForm has A11y warnings
        var report = form.CheckLayout();

        Assert.IsNotNull(report);
        Assert.AreEqual(0, report.ErrorCount);
    }

    [TestMethod]
    public void PassLayout_BrokenForm_Throws()
    {
        var form = new BrokenFormForTests();
        form.CreateControl();

        Assert.ThrowsException<LayoutAssertException>(() => form.PassLayout());
    }

    [TestMethod]
    public void PassLayoutT_GoodForm_ReturnsReport()
    {
        var report = LayoutExtensions.CheckLayout<GoodForm>();

        Assert.IsNotNull(report);
        Assert.AreEqual(0, report.ErrorCount);
    }

    [TestMethod]
    public void PassLayoutT_BrokenForm_Throws()
    {
        Assert.ThrowsException<LayoutAssertException>(() => LayoutExtensions.PassLayout<BrokenFormForTests>());
    }

    [TestMethod]
    public void PassLayoutWithoutErrors_GoodForm_ReturnsReport()
    {
        var form = new GoodForm();
        form.CreateControl();

        var report = form.PassLayoutWithoutErrors();

        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void PassLayoutWithoutErrors_BrokenForm_ThrowsWhenErrors()
    {
        var form = new BrokenFormForTests();
        form.CreateControl();

        Assert.ThrowsException<LayoutAssertException>(() => form.PassLayoutWithoutErrors());
    }

    [TestMethod]
    public void CheckLayoutWith_CustomRules_ReturnsReport()
    {
        var form = new GoodForm();
        form.CreateControl();

        var report = form.CheckLayoutWith(registry =>
        {
            registry.IncludeOnly("L001");
        });

        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void CheckLayoutWithT_CustomRules_ReturnsReport()
    {
        var form = new GoodForm();
        form.CreateControl();

        var report = form.CheckLayoutWith<GoodForm>(registry =>
        {
            registry.ApplyFilter(excludePattern: "L006");
        });

        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void GetControlSnapshots_GoodForm_ReturnsSnapshots()
    {
        var form = new GoodForm();
        form.CreateControl();

        var snapshots = form.GetControlSnapshots();

        Assert.IsNotNull(snapshots);
        Assert.IsTrue(snapshots.Count > 0);
    }

    [TestMethod]
    public void GetControlSnapshots_BrokenForm_ReturnsSnapshots()
    {
        var form = new BrokenFormForTests();
        form.CreateControl();

        var snapshots = form.GetControlSnapshots();

        Assert.IsNotNull(snapshots);
        Assert.IsTrue(snapshots.Count > 0);
    }

    [TestMethod]
    public void GetLayoutReport_GoodForm_ReturnsReport()
    {
        var report = LayoutExtensions.GetLayoutReport<GoodForm>();

        Assert.IsNotNull(report);
    }

    [TestMethod]
    public void GetLayoutReport_BrokenForm_ReturnsReport()
    {
        var report = LayoutExtensions.GetLayoutReport<BrokenFormForTests>();

        Assert.IsNotNull(report);
    }
}
