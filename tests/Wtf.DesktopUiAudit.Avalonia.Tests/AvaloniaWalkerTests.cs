using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Media;
using Wtf.DesktopUiAudit;
using AvaRect = global::Avalonia.Rect;

namespace Wtf.DesktopUiAudit.Avalonia.Tests;

[TestClass]
public class AvaloniaWalkerTests
{
    [TestMethod]
    public void Walk_DuplicateUnnamedContainers_GetPerInstanceKeys()
    {
        // The phantom-parent grouping bug WpfWalker fixed applies here too: sibling rules
        // group by ParentName, so two unrelated unnamed containers sharing the type-name
        // fallback merge into one group and their children get compared as siblings.
        var root = new StackPanel();
        var panelA = new StackPanel();
        panelA.Children.Add(new Border { Width = 20, Height = 10 });
        var panelB = new StackPanel();
        panelB.Children.Add(new Border { Width = 20, Height = 10 });
        root.Children.Add(panelA);
        root.Children.Add(panelB);
        // Same as AvaloniaInspector does before walking: AvaloniaWalker's internal
        // reflection never measures (Measure lives on Layoutable, not StyledElement).
        root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        root.Arrange(new AvaRect(0, 0, 100, 100));

        var rects = AvaloniaWalker.Walk(root);

        var panels = rects.Where(r => r.Type == "StackPanel").ToList();
        Assert.AreEqual(2, panels.Count);
        Assert.AreNotEqual(panels[0].Name, panels[1].Name);

        var borders = rects.Where(r => r.Type == "Border").ToList();
        Assert.AreEqual(2, borders.Count);
        Assert.AreNotEqual(borders[0].ParentName, borders[1].ParentName);
    }

    [TestMethod]
    public void Walk_TemplateParts_AreMarkedAsChrome()
    {
        // Same policy as WpfWalker: parts instantiated by a control template are library
        // chrome and must never feed sibling rules. A FuncControlTemplate subtree gets
        // TemplatedParent on its root and inheritance must cover the rest.
        var host = new ContentControl { Width = 120, Height = 40 };
        host.Template = new FuncControlTemplate<ContentControl>((_, _) =>
        {
            var canvas = new Canvas();
            canvas.Children.Add(new Border { Width = 40, Height = 20 });
            canvas.Children.Add(new Border { Width = 12, Height = 12 });
            return canvas;
        });
        host.ApplyTemplate();
        host.Measure(new Size(200, 100));
        host.Arrange(new AvaRect(0, 0, 200, 100));

        var rects = AvaloniaWalker.Walk(host);

        var parts = rects.Where(r => r.Type == "Border").ToList();
        Assert.AreEqual(2, parts.Count, "template parts stay recorded for reporting");
        Assert.IsTrue(parts.All(p => p.IsTemplateChrome),
            "template-generated parts are chrome, not app layout");
    }

    [TestMethod]
    public void Walk_NestedParents_ProduceRootAbsoluteBounds()
    {
        // L002 compares child vs parent edges; recorded bounds are parent-relative, so the
        // walker must also carry root-absolute bounds (parent offset accumulated).
        var root = new Canvas { Width = 400, Height = 400 };
        var inner = new Canvas { Width = 100, Height = 100 };
        Canvas.SetLeft(inner, 100);
        Canvas.SetTop(inner, 100);
        var leaf = new Border { Width = 20, Height = 10 };
        Canvas.SetLeft(leaf, 10);
        Canvas.SetTop(leaf, 20);
        inner.Children.Add(leaf);
        root.Children.Add(inner);
        root.Measure(new Size(400, 400));
        root.Arrange(new AvaRect(0, 0, 400, 400));

        var rects = AvaloniaWalker.Walk(root);

        var recorded = rects.Single(r => r.Type == "Border");
        Assert.AreEqual(110, recorded.AbsoluteBounds.X, 1);
        Assert.AreEqual(120, recorded.AbsoluteBounds.Y, 1);
    }

    [TestMethod]
    public void Walk_UnmeasuredTree_LaysOutBeforeWalking()
    {
        // Walk()'s layout reflection targeted StyledElement, which has no Measure — the
        // reflection silently no-opped, so a caller that forgot to pre-layout got an empty
        // report with no error. Walk must lay the root out itself.
        var root = new StackPanel();
        root.Children.Add(new Border { Width = 20, Height = 10 });

        var rects = AvaloniaWalker.Walk(root);

        Assert.AreEqual(1, rects.Count, "an unmeasured tree is laid out by Walk itself");
    }

    [TestMethod]
    public void Walk_ToolTipTipAndFontSize_AreRecorded()
    {
        // Control has no plain "ToolTip" property (Tip is ToolTip.Tip attached), and
        // FontSize lives on TemplatedControl — both reflection lookups on Control returned
        // null, so every ToolTip was lost and every font size reported the 12.0 fallback.
        var root = new StackPanel();
        var b = new Button { Width = 20, Height = 10, FontSize = 20 };
        ToolTip.SetTip(b, "hover info");
        root.Children.Add(b);
        root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        root.Arrange(new AvaRect(0, 0, 100, 100));

        var rects = AvaloniaWalker.Walk(root);

        var recorded = rects.Single(r => r.Type == "Button");
        Assert.AreEqual("hover info", recorded.ToolTip);
        Assert.AreEqual(20.0, recorded.FontSize);
    }

    [TestMethod]
    public void Walk_RenderTransform_RecordedBoundsFollowVisualPosition()
    {
        // The typed TransformToVisual is live now (the old reflection never found the
        // extension method): recorded bounds include RenderTransform, matching WpfWalker's
        // visual-space semantics, and work on an unrooted tree. Pinned: layout x=10 plus
        // TranslateTransform(50) records 60, not the raw layout 10.
        var root = new Canvas { Width = 400, Height = 400 };
        var leaf = new Border { Width = 20, Height = 10, RenderTransform = new TranslateTransform(50, 0) };
        Canvas.SetLeft(leaf, 10);
        root.Children.Add(leaf);
        root.Measure(new Size(400, 400));
        root.Arrange(new AvaRect(0, 0, 400, 400));

        var rects = AvaloniaWalker.Walk(root);

        var r = rects.Single();
        Assert.AreEqual(60, r.Bounds.X, 1);
        Assert.AreEqual(60, r.AbsoluteBounds.X, 1);
    }
}
