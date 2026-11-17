using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using LayoutGuard;
using AvaRect = global::Avalonia.Rect;

namespace LayoutGuard.Avalonia.Tests;

/// <summary>
/// End-to-end pipeline pins: real tree through AvaloniaInspector.CheckControl into the
/// shared rule engine. The existing suites cover rules on synthetic rects and the walker
/// in isolation; nothing exercised walk -> convert -> filter -> execute on a live tree.
/// </summary>
[TestClass]
public class AvaloniaInspectorTests
{
    [TestMethod]
    public void CheckControl_OverlappingUserSiblings_FindsL001()
    {
        var canvas = new Canvas { Width = 300, Height = 150 };
        canvas.Children.Add(new Button { Width = 80, Height = 30 });
        var second = new Button { Width = 80, Height = 30 };
        Canvas.SetLeft(second, 40);
        Canvas.SetTop(second, 10);
        canvas.Children.Add(second);

        var report = AvaloniaInspector.CheckControl(canvas, startupDelayMs: 10);

        Assert.AreEqual(1, report.Issues.Count(i => i.RuleId == "L001"),
            "two genuinely overlapping user buttons are one real finding");
    }

    [TestMethod]
    public void CheckControl_ChromeStacking_ExcludedFromRulesButKeptInReport()
    {
        var host = new ContentControl { Width = 120, Height = 40 };
        host.Template = new FuncControlTemplate<ContentControl>((_, _) =>
        {
            var canvas = new Canvas();
            canvas.Children.Add(new Border { Width = 40, Height = 20 });
            canvas.Children.Add(new Border { Width = 12, Height = 12 });
            return canvas;
        });
        host.ApplyTemplate();

        var report = AvaloniaInspector.CheckControl(host, startupDelayMs: 10);

        Assert.IsTrue(report.Controls.Any(c => c.IsTemplateChrome),
            "chrome stays recorded in the report");
        Assert.AreEqual(0, report.Issues.Count(i => i.RuleId == "L001"),
            "stacked template layers are not app overlaps");
    }
}
