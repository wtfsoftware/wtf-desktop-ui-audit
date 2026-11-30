using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Shapes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Wtf.DesktopUiAudit.Wpf.Tests;

/// <summary>
/// Tests for WpfWalker and WpfInspector. WPF has thread affinity, so visual trees
/// are built and walked on a single STA thread (Sta.Run).
/// </summary>
[TestClass]
public class WpfInspectorTests
{
    private static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        if (!thread.Join(TimeSpan.FromSeconds(60)))
            Assert.Fail("STA thread timed out");
        if (error != null)
            ExceptionDispatchInfo.Capture(error).Throw();
    }

    [TestMethod]
    public void Walk_NullRoot_ReturnsEmpty()
    {
        RunSta(() =>
        {
            Assert.AreEqual(0, WpfWalker.Walk((UIElement)null!).Count);
        });
    }

    [TestMethod]
    public void Walk_StackPanel_ReturnsNamedChildrenWithParents()
    {
        RunSta(() =>
        {
            var panel = new StackPanel { Name = "sp" };
            panel.Children.Add(new Button { Name = "btnOk", Content = "OK", Width = 80, Height = 24 });
            panel.Children.Add(new TextBox { Name = "txtName", Width = 120, Height = 22 });

            var rects = WpfWalker.Walk(panel);

            var ok = rects.FirstOrDefault(r => r.Name == "btnOk");
            Assert.IsNotNull(ok, "btnOk should be in the walk results");
            Assert.AreEqual("StackPanel", ok.ParentType);
            Assert.AreEqual("sp", ok.ParentName);
            Assert.IsTrue(ok.Bounds.Width >= 80 && ok.Bounds.Height >= 24);
            Assert.IsTrue(rects.Any(r => r.Name == "txtName"));
        });
    }

    [TestMethod]
    public void Walk_CollapsedChild_IsSkipped()
    {
        RunSta(() =>
        {
            var panel = new StackPanel();
            panel.Children.Add(new Button { Name = "visible", Content = "V", Width = 50, Height = 20 });
            panel.Children.Add(new Button { Name = "hidden", Content = "H", Width = 50, Height = 20, Visibility = Visibility.Collapsed });

            var rects = WpfWalker.Walk(panel);

            Assert.IsTrue(rects.Any(r => r.Name == "visible"));
            Assert.IsFalse(rects.Any(r => r.Name == "hidden"));
        });
    }

    [TestMethod]
    public void Walk_CanvasPositions_AreCaptured()
    {
        RunSta(() =>
        {
            var canvas = new Canvas { Width = 300, Height = 200 };
            var r1 = new Rectangle { Width = 40, Height = 40, Fill = System.Windows.Media.Brushes.Black };
            var r2 = new Rectangle { Width = 40, Height = 40, Fill = System.Windows.Media.Brushes.Black };
            Canvas.SetLeft(r1, 100);
            Canvas.SetTop(r1, 50);
            canvas.Children.Add(r1);
            canvas.Children.Add(r2);

            var rects = WpfWalker.Walk(canvas);

            var first = rects.FirstOrDefault(r => r.Type == "Rectangle" && Math.Abs(r.Bounds.X - 100) < 1);
            Assert.IsNotNull(first, "Rectangle positioned via Canvas.Left should report its X");
            Assert.AreEqual(100, first.CanvasLeft);
            Assert.AreEqual(50, first.CanvasTop);
        });
    }

    [TestMethod]
    public void Walk_AutomationNameAndToolTip_AreCaptured()
    {
        RunSta(() =>
        {
            var panel = new StackPanel();
            var btn = new Button { Content = "Save", Width = 80, Height = 24, ToolTip = "Save the file" };
            AutomationProperties.SetName(btn, "Save button");
            panel.Children.Add(btn);

            var rects = WpfWalker.Walk(panel);

            var saved = rects.First(r => r.AccessibleName == "Save button");
            Assert.AreEqual("Save the file", saved.ToolTip);
        });
    }

    [TestMethod]
    public void Walk_NestedPanels_DepthIncreases()
    {
        RunSta(() =>
        {
            var outer = new StackPanel { Name = "outer" };
            var inner = new StackPanel { Name = "inner" };
            inner.Children.Add(new Button { Name = "deep", Content = "D", Width = 40, Height = 20 });
            outer.Children.Add(inner);

            var rects = WpfWalker.Walk(outer);

            var innerRect = rects.First(r => r.Name == "inner");
            var deepRect = rects.First(r => r.Name == "deep");
            Assert.IsTrue(deepRect.Depth > innerRect.Depth, "nested child must be deeper than its panel");
        });
    }

    [TestMethod]
    public void Walk_TemplatePartsSkipped_ContentNameFallback()
    {
        RunSta(() =>
        {
            var panel = new StackPanel();
            panel.Children.Add(new Button { Content = "Click", Width = 80, Height = 24 });

            var rects = WpfWalker.Walk(panel);

            var button = rects.Single(r => r.Type == "Button");
            Assert.AreEqual("Click", button.AccessibleName, "string Content is the UIA name fallback");
            Assert.IsFalse(rects.Any(r => r.Type == "ContentPresenter" || r.Type == "Border" || r.Type == "TextBlock"),
                "unnamed template parts must not be recorded");
        });
    }

    [TestMethod]
    public void Walk_UnnamedControl_NameFallsBackToType()
    {
        RunSta(() =>
        {
            var panel = new StackPanel();
            panel.Children.Add(new Button { Content = "x", Width = 40, Height = 20 });

            var button = WpfWalker.Walk(panel).Single(r => r.Type == "Button");

            Assert.AreEqual("Button", button.Name, "x:Name-less controls must be identifiable in reports");
        });
    }

    [TestMethod]
    public void Walk_UnselectedTabContent_IsIncluded_AndSelectionRestored()
    {
        RunSta(() =>
        {
            var tabs = new TabControl { Width = 300, Height = 150 };
            tabs.Items.Add(new TabItem { Header = "One", Content = new Button { Name = "inTab1", Content = "1", Width = 60, Height = 24 } });
            tabs.Items.Add(new TabItem { Header = "Two", Content = new Button { Name = "inTab2", Content = "2", Width = 60, Height = 24 } });
            var control = new UserControl { Content = tabs, Width = 300, Height = 150 };

            var rects = WpfWalker.Walk(control);

            Assert.IsTrue(rects.Any(r => r.Name == "inTab1"), "active tab content walked by the main pass");
            Assert.IsTrue(rects.Any(r => r.Name == "inTab2"), "inactive tab content must be materialized and walked");
            Assert.AreEqual(0, tabs.SelectedIndex, "selection must be restored after the walk");
        });
    }

    [TestMethod]
    public void CheckWithRules_SamePlaceInDifferentTabs_NoOverlapIssue()
    {
        RunSta(() =>
        {
            // Two tabs with a same-sized unnamed button each: they occupy the same host
            // rectangle but are never visible together, so WPF004 must stay silent.
            var tabs = new TabControl { Width = 300, Height = 150 };
            tabs.Items.Add(new TabItem { Header = "One", Content = new Button { Content = "1", Width = 100, Height = 30 } });
            tabs.Items.Add(new TabItem { Header = "Two", Content = new Button { Content = "2", Width = 100, Height = 30 } });
            var control = new UserControl { Content = tabs, Width = 300, Height = 150 };

            var report = WpfInspector.CheckWithRules(
                control,
                rules => rules.Register<Headless.WpfRules.ControlOverlapRule>(),
                startupDelayMs: 10);

            Assert.AreEqual(0, report.Issues.Count, "tabs are not visible together — no cross-tab overlap");
        });
    }

    [TestMethod]
    public void Walk_TabExpansionDisabled_SkipsInactiveTab()
    {
        RunSta(() =>
        {
            var tabs = new TabControl { Width = 300, Height = 150 };
            tabs.Items.Add(new TabItem { Header = "One", Content = new Button { Name = "inTab1", Content = "1", Width = 60, Height = 24 } });
            tabs.Items.Add(new TabItem { Header = "Two", Content = new Button { Name = "inTab2", Content = "2", Width = 60, Height = 24 } });
            var control = new UserControl { Content = tabs, Width = 300, Height = 150 };

            var rects = WpfWalker.Walk(control, expandTabs: false);

            Assert.IsTrue(rects.Any(r => r.Name == "inTab1"), "active tab is always walked");
            Assert.IsFalse(rects.Any(r => r.Name == "inTab2"), "--no-tab-expansion keeps inactive tabs untouched");
        });
    }

    [TestMethod]
    public void Walk_SelectionChangedThrows_TabSkipped_WalkCompletes()
    {
        RunSta(() =>
        {
            var tabs = new TabControl { Width = 300, Height = 150 };
            tabs.Items.Add(new TabItem { Header = "One", Content = new Button { Name = "inTab1", Content = "1", Width = 60, Height = 24 } });
            tabs.Items.Add(new TabItem { Header = "Two", Content = new Button { Name = "inTab2", Content = "2", Width = 60, Height = 24 } });
            tabs.SelectionChanged += (s, e) =>
            {
                if (e.AddedItems.Count > 0 && (e.AddedItems[0] as TabItem)?.Header as string == "Two")
                    throw new InvalidOperationException("app handler exploded");
            };
            var control = new UserControl { Content = tabs, Width = 300, Height = 150 };

            var rects = WpfWalker.Walk(control);

            Assert.IsTrue(rects.Any(r => r.Name == "inTab1"), "the check completes despite the throwing handler");
            Assert.IsFalse(rects.Any(r => r.Name == "inTab2"), "only the tab whose handler threw stays unchecked");
            Assert.AreEqual(0, tabs.SelectedIndex, "selection is restored even when the handler throws");
        });
    }

    [TestMethod]
    public void Walk_ItemsSourceTabs_WalkCompletes_AndSelectionRestored()
    {
        RunSta(() =>
        {
            // Data-item tabs exercise the snapshot/restore path in the expansion. Note the
            // WPF limitation this documents: ItemTemplate realizes in the HEADERS headless;
            // the content host only realizes explicit TabItem.Content or implicit
            // DataType templates from app resources — so assert robustness, not content.
            var tabs = new TabControl
            {
                Width = 300,
                Height = 150,
                ItemsSource = new[] { "A", "B" },
            };
            var control = new UserControl { Content = tabs, Width = 300, Height = 150 };

            var rects = WpfWalker.Walk(control);

            Assert.AreEqual(2, rects.Count(r => r.Type == "TabItem"), "both tab headers are walked");
            Assert.AreEqual(0, tabs.SelectedIndex, "selection is restored after the walk");
        });
    }

    [TestMethod]
    public void CheckWindow_Null_ThrowsArgumentNullException()
    {
        Assert.ThrowsException<ArgumentNullException>(() => WpfInspector.CheckWindow(null!));
    }

    [TestMethod]
    public void CheckUserControl_Null_ThrowsArgumentNullException()
    {
        Assert.ThrowsException<ArgumentNullException>(() => WpfInspector.CheckUserControl(null!));
    }

    [TestMethod]
    public void CheckWindow_OverlappingButtons_FindsControlsAndOverlap()
    {
        RunSta(() =>
        {
            var canvas = new Canvas();
            canvas.Children.Add(new Button { Name = "a", Content = "A", Width = 120, Height = 40 });
            var b = new Button { Name = "b", Content = "B", Width = 120, Height = 40 };
            Canvas.SetLeft(b, 60);
            Canvas.SetTop(b, 25);
            canvas.Children.Add(b);
            var window = new Window { Content = canvas, Width = 300, Height = 200 };

            var report = WpfInspector.CheckWindow(window, startupDelayMs: 10);

            Assert.IsTrue(report.Controls.Count >= 2, "window content must be walked");
            Assert.IsTrue(report.Issues.Any(i => i.RuleId == "L001"), "overlap should be detected");
        });
    }

    [TestMethod]
    public void CheckUserControl_GridWithButtons_ReturnsReport()
    {
        RunSta(() =>
        {
            var grid = new Grid { Width = 300, Height = 200 };
            grid.Children.Add(new Button { Name = "btnOk", Content = "OK", Width = 80, Height = 24 });
            var control = new UserControl { Content = grid, Width = 300, Height = 200 };

            var report = WpfInspector.CheckUserControl(control, startupDelayMs: 10);

            Assert.IsNotNull(report);
            Assert.IsTrue(report.Controls.Count > 0, "report should contain walked controls");
        });
    }

    [TestMethod]
    public void CheckUserControlAsync_OwnerNotPumping_ThrowsTimeout()
    {
        var ready = new ManualResetEventSlim();
        var release = new ManualResetEventSlim();
        UserControl? control = null;
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                var grid = new Grid { Width = 100, Height = 80 };
                grid.Children.Add(new Button { Content = "X", Width = 50, Height = 20 });
                control = new UserControl { Content = grid, Width = 100, Height = 80 };
                ready.Set();
                release.Wait(); // hold the thread so its dispatcher never pumps
            }
            catch (Exception ex) { error = ex; ready.Set(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.IsTrue(ready.Wait(TimeSpan.FromSeconds(10)));

        try
        {
            var ex = Assert.ThrowsException<TimeoutException>(() =>
                WpfInspector.CheckUserControlAsync(control!, startupDelayMs: 0, timeoutSeconds: 1).GetAwaiter().GetResult());
            StringAssert.Contains(ex.Message, "pumping");
        }
        finally
        {
            release.Set();
            thread.Join(TimeSpan.FromSeconds(10));
            if (error != null)
                ExceptionDispatchInfo.Capture(error).Throw();
        }
    }

    [TestMethod]
    public void CheckWithRules_CustomRuleRegistry_RunsOnlyRegisteredRules()
    {
        RunSta(() =>
        {
            var panel = new StackPanel { Width = 300 };
            panel.Children.Add(new Button
            {
                Name = "far",
                Content = "X",
                Width = 50,
                Height = 20,
                Margin = new Thickness(60, 0, 0, 0),
            });
            var control = new UserControl { Content = panel, Width = 300, Height = 100 };

            var report = WpfInspector.CheckWithRules(
                control,
                rules => rules.Register<Headless.WpfRules.MarginOverflowRule>(),
                startupDelayMs: 10);

            Assert.IsTrue(report.Issues.Any(i => i.RuleId == "WPF002"),
                "excessive left margin should trigger WPF002");
        });
    }

    [TestMethod]
    public void CheckWithRules_OverlappingAndUnnamedButtons_TriggersWpf004AndWpf005()
    {
        RunSta(() =>
        {
            // Canvas: children can overlap freely — the classic unclickable-button bug.
            var canvas = new Canvas { Width = 300, Height = 100 };
            var covered = new Button { Name = "covered", Width = 100, Height = 30 };
            Canvas.SetLeft(covered, 10); Canvas.SetTop(covered, 10);
            var onTop = new Button { Name = "onTop", Width = 100, Height = 30 };
            Canvas.SetLeft(onTop, 50); Canvas.SetTop(onTop, 15);
            var named = new Button { Name = "named", Width = 60, Height = 24 };
            System.Windows.Automation.AutomationProperties.SetName(named, "Delete");
            Canvas.SetLeft(named, 200); Canvas.SetTop(named, 60);
            canvas.Children.Add(covered);
            canvas.Children.Add(onTop);
            canvas.Children.Add(named);
            var control = new UserControl { Content = canvas, Width = 300, Height = 100 };

            var report = WpfInspector.CheckWithRules(
                control,
                rules => rules
                    .Register<Headless.WpfRules.ControlOverlapRule>()
                    .Register<Headless.WpfRules.MissingAutomationNameRule>(),
                startupDelayMs: 10);

            Assert.AreEqual(1, report.Issues.Count(i => i.RuleId == "WPF004"),
                "the two overlapping buttons are one WPF004 issue");
            var wpf005 = report.Issues.Where(i => i.RuleId == "WPF005").Select(i => i.ControlName).ToList();
            CollectionAssert.Contains(wpf005, "covered");
            CollectionAssert.Contains(wpf005, "onTop");
            CollectionAssert.DoesNotContain(wpf005, "named", "AutomationProperties.Name satisfies WPF005");
        });
    }

    [TestMethod]
    public void CheckUserControl_DefaultRules_RunWpfRules()
    {
        // Regression guard: WPF00x rules were once absent from the default registry,
        // so plain CheckUserControl/check-wpf never ran them without explicit Register.
        RunSta(() =>
        {
            var panel = new StackPanel();
            panel.Children.Add(new Button { Name = "iconOnly", Width = 32, Height = 32 });
            var control = new UserControl { Content = panel, Width = 200, Height = 100 };

            var report = WpfInspector.CheckUserControl(control, startupDelayMs: 10);

            Assert.IsTrue(report.Issues.Any(i => i.RuleId == "WPF005"),
                "the default rule set must include the WPF rules");
        });
    }

    [TestMethod]
    public void ParseXaml_ClassAndEventHandlers_Stripped_AndParses()
    {
        RunSta(() =>
        {
            const string xaml =
                "<Window xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"" +
                " xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"" +
                " x:Class=\"App.MainWin\" Width=\"200\" Height=\"100\" Loaded=\"Window_Loaded\">" +
                "<StackPanel><Button x:Name=\"go\" Content=\"Go\" Click=\"Go_Click\"/></StackPanel></Window>";

            var root = WpfInspector.ParseXaml(xaml);

            var window = root as Window;
            Assert.IsNotNull(window, "x:Class, Loaded and Click are stripped so the parse succeeds");
            Assert.IsNotNull(window!.FindName("go"), "the named button survives the strip");
        });
    }

    [TestMethod]
    public void ParseXaml_PlainXaml_ParsesUnchanged()
    {
        RunSta(() =>
        {
            var root = WpfInspector.ParseXaml(
                "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" Width=\"10\"/>");

            Assert.IsInstanceOfType(root, typeof(Grid));
        });
    }

    [TestMethod]
    [Timeout(15000)]
    public void CheckWindow_BlockedDispatcher_ThrowsTimeout()
    {
        // Owner thread creates the window, then blocks without pumping its dispatcher —
        // the sync overload must give up after timeoutSeconds instead of hanging forever.
        var created = new ManualResetEventSlim();
        var release = new ManualResetEventSlim();
        Window? window = null;
        var thread = new Thread(() =>
        {
            window = new Window { Content = new Button { Content = "OK", Width = 80 } };
            created.Set();
            release.Wait();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.IsBackground = true;
        thread.Start();
        Assert.IsTrue(created.Wait(TimeSpan.FromSeconds(10)), "STA thread did not create the window");
        try
        {
            var ex = Assert.ThrowsException<TimeoutException>(
                () => WpfInspector.CheckWindow(window!, startupDelayMs: 0, timeoutSeconds: 1));
            StringAssert.Contains(ex.Message, "not pumping");
        }
        finally
        {
            release.Set();
            thread.Join(TimeSpan.FromSeconds(5));
        }
    }

    [TestMethod]
    public void CheckUserControl_ControlWithOwnContent_NoPhantomOverlap()
    {
        // The walk used to key every element's parent by the type name of its immediate
        // visual parent, so a control and the content it hosts both landed in the
        // "ContentPresenter" sibling group and L001 reported them as overlapping.
        RunSta(() =>
        {
            var content = new Grid { Width = 100, Height = 100 };
            var view = new UserControl { Content = content };

            var report = WpfInspector.CheckUserControl(
                new ContentControl { Content = view, Width = 200, Height = 120 }, startupDelayMs: 10);

            Assert.AreEqual(0, report.Issues.Count(i => i.RuleId == "L001"),
                "a control and the content it hosts are not overlapping siblings");
        });
    }

    [TestMethod]
    public void Walk_ChildrenOfDifferentUnnamedContainers_GetDistinctParentKeys()
    {
        // Two Grids without x:Name are different containers: their children must not
        // share a parent key, or overlap rules compare controls from unrelated subtrees.
        RunSta(() =>
        {
            var root = new StackPanel();
            var gridA = new Grid();
            gridA.Children.Add(new Button { Content = "a", Width = 40, Height = 20 });
            var gridB = new Grid();
            gridB.Children.Add(new Button { Content = "b", Width = 40, Height = 20 });
            root.Children.Add(gridA);
            root.Children.Add(gridB);

            var rects = WpfWalker.Walk(root);

            var parentA = rects.Single(r => r.Type == "Button" && r.AccessibleName == "a").ParentName;
            var parentB = rects.Single(r => r.Type == "Button" && r.AccessibleName == "b").ParentName;
            Assert.AreNotEqual(parentA, parentB, "each unnamed container needs its own key");
        });
    }

    [TestMethod]
    public void Walk_ExplicitWidth_MeasuresConstrained()
    {
        // An unbounded measure makes wrapped content report its full natural width;
        // the root's declared Width/Height must constrain headless measure/arrange.
        RunSta(() =>
        {
            var panel = new StackPanel { Width = 300, Height = 100 };
            panel.Children.Add(new TextBox
            {
                TextWrapping = TextWrapping.Wrap,
                Text = new string('W', 120),
            });

            var textBox = WpfWalker.Walk(panel).Single(r => r.Type == "TextBox");

            Assert.IsTrue(textBox.Bounds.Width <= 300,
                $"wrapped text must be measured against the declared width, got {textBox.Bounds.Width}");
        });
    }

    [TestMethod]
    public void CheckWindow_LongWrappedText_MeasuredAtWindowSize()
    {
        // The window check walks the (sizeless) content; measuring it unbounded lets
        // wrapped text report beyond the window edge and WPF002 fires on real layouts.
        RunSta(() =>
        {
            var text = new TextBox { TextWrapping = TextWrapping.Wrap, Text = new string('W', 120) };
            var window = new Window { Content = text, Width = 300, Height = 150 };

            var report = WpfInspector.CheckWindow(window, startupDelayMs: 10);

            Assert.AreEqual(0, report.Issues.Count(i => i.RuleId == "WPF002"),
                "content must be measured at the window's declared size");
        });
    }

    [TestMethod]
    public void CheckUserControl_ControlTemplateChrome_NoPhantomOverlap()
    {
        // Real-world shape of the noise: a WPF-UI ToggleSwitch reports its own template
        // parts (ToggleRectangle vs ActiveToggleRectangle...) as overlapping siblings.
        // Parts instantiated by a ControlTemplate are library chrome and must not feed
        // L001 — but they must still be recorded (asserted below, so the test cannot
        // pass vacuously).
        RunSta(() =>
        {
            var template = (System.Windows.Controls.ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Control'>" +
                "<Grid>" +
                "<Rectangle x:Name='PART_Track' Width='40' Height='20' Fill='Gray'/>" +
                "<Rectangle x:Name='PART_Knob' Width='12' Height='12' Fill='White'/>" +
                "</Grid></ControlTemplate>");
            var toggle = new System.Windows.Controls.Control
            {
                Template = template,
                Width = 44,
                Height = 24,
            };

            var report = WpfInspector.CheckUserControl(
                new ContentControl { Content = toggle, Width = 300, Height = 150 }, startupDelayMs: 10);

            Assert.IsTrue(report.Controls.Any(c => c.Name == "PART_Track"),
                "named template parts stay recorded");
            Assert.AreEqual(0, report.Issues.Count(i => i.RuleId == "L001"),
                "template parts stacked by design are not overlap findings");
        });
    }

    [TestMethod]
    public void CheckUserControl_UserSiblingsStillChecked_AroundChromeSuppression()
    {
        // Guard against over-suppression: authored markup overlapping inside a plain
        // host must stay an L001 finding no matter how chrome is classified.
        RunSta(() =>
        {
            var grid = new Grid();
            grid.Children.Add(new Button { Content = "a", Width = 80, Height = 30, HorizontalAlignment = HorizontalAlignment.Left });
            var b = new Button { Content = "b", Width = 80, Height = 30, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(40, 10, 0, 0) };
            grid.Children.Add(b);

            var report = WpfInspector.CheckUserControl(
                new ContentControl { Content = grid, Width = 300, Height = 150 }, startupDelayMs: 10);

            Assert.AreEqual(1, report.Issues.Count(i => i.RuleId == "L001"),
                "user-authored overlapping siblings must still be reported");
        });
    }

    [TestMethod]
    public void CheckUserControl_ChildWithinOffsetParent_NotReportedClipped()
    {
        // WPF bounds are root-absolute: clipping must compare child vs parent edges,
        // not child's absolute right against the parent's width.
        RunSta(() =>
        {
            var panel = new StackPanel { Margin = new Thickness(16, 16, 0, 0) };
            panel.Children.Add(new Button { Content = "ok", Width = 60, Height = 20 });

            var report = WpfInspector.CheckUserControl(
                new ContentControl { Content = panel, Width = 300, Height = 120 }, startupDelayMs: 10);

            Assert.AreEqual(0, report.Issues.Count(i => i.RuleId == "L002"),
                "the button sits inside the offset panel — nothing is clipped");
        });
    }

    [TestMethod]
    public void CheckUserControl_TemplateChrome_ExcludedFromAllRuleInputs()
    {
        // Chrome suppression started as an L001/L002-only patch, so every other rule kept
        // judging template internals (a11y naming, minimum sizes, fixed-size hints): one
        // templated control produced a stack of WPF005 findings for its unnamed parts.
        // Policy: rules never see chrome; report.Controls keeps it for inspection.
        RunSta(() =>
        {
            var template = (System.Windows.Controls.ControlTemplate)System.Windows.Markup.XamlReader.Parse(
                "<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Control'>" +
                "<Canvas>" +
                "<Button x:Name='PART_On' Width='40' Height='20' Canvas.Left='0' Canvas.Top='0'/>" +
                "<Button x:Name='PART_Off' Width='40' Height='20' Canvas.Left='60' Canvas.Top='0'/>" +
                "</Canvas></ControlTemplate>");
            var host = new System.Windows.Controls.Control
            {
                Template = template,
                Width = 120,
                Height = 40,
            };

            var report = WpfInspector.CheckUserControl(
                new ContentControl { Content = host, Width = 300, Height = 150 }, startupDelayMs: 10);

            Assert.IsTrue(report.Controls.Any(c => c.Name == "PART_On" && c.IsTemplateChrome),
                "chrome stays recorded in the report");
            Assert.AreEqual(0, report.Issues.Count(i => i.RuleId == "WPF005"),
                "unnamed template buttons are library internals, not app a11y findings");
        });
    }
}

