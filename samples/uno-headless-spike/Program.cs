// Uno Skia headless spike (PLAN.md roadmap v3): can we walk the visual tree and
// read REAL layout bounds without a display, then run an overlap rule?
// VERDICT 2026-11-10: PASS. Deliberately NOT in Wtf.DesktopUiAudit.slnx — needs Uno 7.x
// preview SDK and net10.0; module build waits for user demand (see PLAN.md Decision Log).
using System;
using Uno.UI.Hosting;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;

var host = UnoPlatformHostBuilder.Create()
    .App(() => new SpikeApp())
    .UseHeadless(o => o.WithSize(400, 300).WithDpi(96))
    .Build();

host.Run();
return P.Fail;

static class P { public static int Fail; }

class SpikeApp : Application
{
    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        var window = new Window();

        // Canvas with absolute positions: A overlaps B, C is clean.
        var canvas = new Canvas();
        var a = Box("A", 200, 100); Place(canvas, a, 10, 10);
        var b = Box("B", 200, 100); Place(canvas, b, 150, 50);   // overlaps A
        var c = Box("C", 100, 50);  Place(canvas, c, 10, 220);   // clean

        canvas.Loaded += (_, _) =>
        {
            // One render tick to settle ActualWidth/Height.
            void OnRendering(object? s, object e)
            {
                CompositionTarget.Rendering -= OnRendering;
                RunChecks(window, a, b, c);
                Exit();
            }
            CompositionTarget.Rendering += OnRendering;
        };

        window.Content = canvas;
        window.Activate();
    }

    static Border Box(string name, double w, double h) =>
        new() { Name = name, Width = w, Height = h, Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 128, 128, 128)) };

    static void Place(Canvas canvas, UIElement el, double x, double y)
    {
        Canvas.SetLeft(el, x);
        Canvas.SetTop(el, y);
        canvas.Children.Add(el);
    }

    static void RunChecks(Window window, FrameworkElement a, FrameworkElement b, FrameworkElement c)
    {
        Console.WriteLine($"actualWidth(window content) = {(window.Content is FrameworkElement fe ? fe.ActualWidth : -1)}");
        var ra = Bounds(a); var rb = Bounds(b); var rc = Bounds(c);
        Console.WriteLine($"A bounds = {ra}");
        Console.WriteLine($"B bounds = {rb}");
        Console.WriteLine($"C bounds = {rc}");

        bool ab = Overlaps(ra, rb), ac = Overlaps(ra, rc), bc = Overlaps(rb, rc);
        Console.WriteLine($"SPIKE overlap(A,B) = {ab} (expect True)");
        Console.WriteLine($"SPIKE overlap(A,C) = {ac} (expect False)");
        Console.WriteLine($"SPIKE overlap(B,C) = {bc} (expect False)");

        bool boundsReal = ra.Width == 200 && rb.Width == 200 && rc.Width == 100 && ra.X == 10 && rb.X == 150;
        bool logicOk = ab && !ac && !bc;
        Console.WriteLine(boundsReal && logicOk ? "SPIKE RESULT: PASS — real bounds headless" : "SPIKE RESULT: FAIL");
        P.Fail = boundsReal && logicOk ? 0 : 1;
    }

    // Walk up to the window root and take absolute transform bounds, like ControlWalker does for WinForms.
    static Rect Bounds(FrameworkElement el) =>
        el.TransformToVisual(null).TransformBounds(new Rect(0, 0, el.ActualWidth, el.ActualHeight));

    static bool Overlaps(Rect x, Rect y) =>
        x.Left < y.Right && y.Left < x.Right && x.Top < y.Bottom && y.Top < x.Bottom;
}
