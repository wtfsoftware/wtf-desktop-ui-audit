using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using SWRect = System.Windows.Rect;

namespace Wtf.DesktopUiAudit;

/// <summary>
/// Recursively walks a WPF visual tree and collects geometry snapshots.
/// </summary>
public static class WpfWalker
{
    public static List<WpfControlRect> Walk(UIElement root, bool expandTabs = true, Size? constraint = null)
    {
        var results = new List<WpfControlRect>();
        if (root is null)
            return results;

        try
        {
            // An unbounded measure lets wrapping content report its full natural width;
            // a declared constraint (e.g. the window size) keeps layout realistic.
            Size available = constraint ?? new Size(double.PositiveInfinity, double.PositiveInfinity);
            root.Measure(available);
            root.Arrange(new SWRect(root.DesiredSize));
        }
        catch
        {
            // Ignored if element is not yet measured
        }

        var scope = new WalkScope();
        SWRect rootRect = GetBounds(root, root);
        WalkRecursive(root, results, 0, rootRect, root, scope, KeyFor(root, scope), root.GetType().Name);
        if (expandTabs)
            ExpandUnselectedTabs(root, results, scope);
        return results;
    }

    // Unselected TabItem content never materializes in the visual tree, so a plain walk
    // only ever checks the active tab. Temporarily select each other tab (its content is
    // laid out under the control's PART_SelectedContentHost), walk that subtree, then
    // restore the selection. Side effect: the app's SelectionChanged handlers run during
    // the check — a handler that throws leaves only that tab unchecked.
    private static void ExpandUnselectedTabs(UIElement root, List<WpfControlRect> results, WalkScope scope)
    {
        var processed = new HashSet<TabControl>();
        var pending = new List<TabControl>();
        CollectTabControllers(root, pending);
        for (int p = 0; p < pending.Count; p++)
        {
            var tc = pending[p];
            if (!processed.Add(tc))
                continue;
            tc.ApplyTemplate();
            if (tc.Template?.FindName("PART_SelectedContentHost", tc) is not ContentPresenter host)
                continue;

            var original = tc.SelectedItem;
            // Snapshot: a SelectionChanged handler could mutate Items mid-loop.
            var items = new List<object?>();
            foreach (var item in tc.Items)
                items.Add(item);
            int depth = DepthOf(tc, root) + 1;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (ReferenceEquals(item, original))
                    continue;
                try
                {
                    tc.SelectedItem = item;
                    tc.UpdateLayout();
                    // Content of every tab hangs under the same host, so tag the recorded
                    // parent with the tab index — otherwise sibling overlap rules would
                    // compare controls from different tabs that share the host's rectangle.
                    WalkRecursive(host, results, depth, GetBounds(host, root), root,
                        scope, KeyFor(tc, scope) + "[" + i + "]", "TabControl");
                    CollectTabControllers(host, pending);
                }
                catch
                {
                    // A SelectionChanged handler or template threw: skip only this tab.
                }
                finally
                {
                    tc.SelectedItem = original;
                }
            }
        }
    }

    private static void CollectTabControllers(DependencyObject node, List<TabControl> into)
    {
        if (node is TabControl self)
            into.Add(self);
        int count = VisualTreeHelper.GetChildrenCount(node);
        for (int i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(node, i);
            if (child is TabControl tc)
                into.Add(tc);
            CollectTabControllers(child, into);
        }
    }

    private static int DepthOf(DependencyObject node, UIElement root)
    {
        int depth = 0;
        var current = VisualTreeHelper.GetParent(node);
        while (current != null && !ReferenceEquals(current, root))
        {
            depth++;
            current = VisualTreeHelper.GetParent(current);
        }
        return depth;
    }

    public static List<WpfControlRect> Walk(FrameworkElement root, bool expandTabs = true, Size? constraint = null)
    {
        return Walk(root as UIElement, expandTabs, constraint);
    }

    /// <summary>Per-walk identity scope: one unique key per element instance (x:Name or
    /// type name; duplicates get "#2", "#3", ...). Mirrors ControlWalker.NameScope —
    /// rules group siblings by ParentName, so per-instance keys keep unnamed containers
    /// in unrelated subtrees from merging into phantom sibling groups.</summary>
    private sealed class WalkScope
    {
        internal readonly Dictionary<DependencyObject, string> Assigned = new();
        internal readonly HashSet<string> Used = new();
    }

    private static string KeyFor(DependencyObject obj, WalkScope scope)
    {
        if (scope.Assigned.TryGetValue(obj, out var existing))
            return existing;
        string baseName = GetElementName(obj);
        string name = baseName;
        for (int i = 2; !scope.Used.Add(name); i++)
            name = baseName + "#" + i;
        scope.Assigned[obj] = name;
        return name;
    }

    private static void WalkRecursive(DependencyObject parent, List<WpfControlRect> results, int depth, SWRect? parentBounds, UIElement root,
        WalkScope scope, string parentKey, string parentType, bool parentChrome = false)
    {
        int childCount = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < childCount; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is not UIElement uiElement)
                continue;

            if (uiElement.Visibility != Visibility.Visible)
                continue;

            // Record user-meaningful elements only (controls, panels, shapes); template
            // plumbing (Border, ContentPresenter, TextBlock) is descended but not recorded —
            // it has no user meaning and duplicates names across controls.
            bool record = child is System.Windows.Controls.Control or System.Windows.Controls.Panel or Shape;

            SWRect bounds = GetBounds(uiElement, root);
            if (bounds.IsEmpty || (bounds.Width < 0.5 || bounds.Height < 0.5))
                continue;

            if (!record)
            {
                // Template plumbing is descended but not recorded: the nearest recorded
                // ancestor's key must survive the pass-through, or descendants would be
                // grouped as siblings of unrelated subtrees behind a wrapper type name.
                WalkRecursive(child, results, depth + 1, bounds, root, scope, parentKey, parentType, parentChrome);
                continue;
            }

            FrameworkElement? fe = child as FrameworkElement;
            // KeyFor keeps the type-name fallback for readability but guarantees one
            // unique key per instance, so sibling grouping is per real container.
            string name = KeyFor(child, scope);
            string parentName = parentKey;
            string type = child.GetType().Name;
            // Chrome (library template internals) never feeds sibling rules: elements
            // instantiated by a template carry TemplatedParent, and content injected by
            // style setters below a chrome ancestor (no TemplatedParent of its own)
            // inherits it. Limit: content generated from user DataTemplates also carries
            // TemplatedParent, so items inside lists/grids pause from L001/L002;
            // app-authored markup stays checked (walked containers propagate chrome).
            bool isTemplateChrome = parentChrome || fe?.TemplatedParent is not null;

            double fontSize = fe is not null ? TextElement.GetFontSize(fe) : 12.0;
            string? accessibleName = fe is not null ? System.Windows.Automation.AutomationProperties.GetName(fe) : null;
            // WPF derives the UIA name from string Content when AutomationProperties.Name is unset.
            if (string.IsNullOrEmpty(accessibleName) && (fe as System.Windows.Controls.ContentControl)?.Content is string contentText)
                accessibleName = contentText;
            string? toolTip = fe?.ToolTip?.ToString();
            double opacity = fe?.Opacity ?? 1.0;
            bool isEnabled = fe?.IsEnabled ?? true;

            Canvas? canvasParent = parent as Canvas;
            double? canvasLeft = null;
            double? canvasTop = null;
            if (canvasParent is not null && fe is not null)
            {
                canvasLeft = Canvas.GetLeft(fe);
                canvasTop = Canvas.GetTop(fe);
            }

            Grid? gridParent = parent as Grid;
            GridLength? gridRow = null;
            GridLength? gridColumn = null;
            if (gridParent is not null && fe is not null)
            {
                gridRow = new GridLength(Grid.GetRow(fe));
                gridColumn = new GridLength(Grid.GetColumn(fe));
            }

            StackPanel? spParent = parent as StackPanel;
            StackPanelOrientation? stackOrientation = null;
            if (spParent is not null)
            {
                stackOrientation = spParent.Orientation == Orientation.Horizontal
                    ? StackPanelOrientation.Horizontal
                    : StackPanelOrientation.Vertical;
            }

            Dock? dock = null;
            if (parent.GetType().Name == "DockPanel" && fe is not null)
            {
                var dockAttached = DockPanel.GetDock(fe);
                dock = dockAttached;
            }

            Transform? renderTransform = null;
            if (fe is not null && !fe.RenderTransform.Equals(Transform.Identity))
            {
                renderTransform = fe.RenderTransform;
            }

            results.Add(new WpfControlRect(
                name,
                type,
                bounds,
                fe?.ActualWidth ?? bounds.Width,
                fe?.ActualHeight ?? bounds.Height,
                fe?.HorizontalAlignment ?? HorizontalAlignment.Left,
                fe?.VerticalAlignment ?? VerticalAlignment.Top,
                fe?.Margin ?? new Thickness(),
                fe is not null ? new Thickness() : new Thickness(),
                uiElement.Visibility == Visibility.Visible,
                isEnabled,
                uiElement.IsVisible,
                parentName,
                parentType,
                depth,
                fontSize,
                accessibleName,
                toolTip,
                opacity,
                renderTransform,
                canvasParent,
                canvasLeft,
                canvasTop,
                gridRow,
                gridColumn,
                stackOrientation,
                dock,
                fe?.HorizontalAlignment,
                isTemplateChrome));

            WalkRecursive(child, results, depth + 1, bounds, root, scope, name, type, isTemplateChrome);
        }
    }

    private static SWRect GetBounds(UIElement element, UIElement root)
    {
        try
        {
            if (element is FrameworkElement fe)
            {
                GeneralTransform? transform = element.TransformToAncestor(root);
                if (transform is not null)
                {
                    SWRect bounds = transform.TransformBounds(new SWRect(0, 0, fe.ActualWidth, fe.ActualHeight));
                    if (!bounds.IsEmpty)
                        return bounds;
                }
            }
        }
        catch
        {
            // Ignored
        }

        try
        {
            if (element is FrameworkElement fe)
            {
                return new SWRect(0, 0, fe.ActualWidth, fe.ActualHeight);
            }
        }
        catch
        {
            // Ignored
        }

        return new SWRect(0, 0, 0, 0);
    }

    private static string GetElementName(DependencyObject obj)
    {
        if (obj is FrameworkElement fe && !string.IsNullOrEmpty(fe.Name))
            return fe.Name;
        if (obj is FrameworkContentElement fce && !string.IsNullOrEmpty(fce.Name))
            return fce.Name;
        return obj.GetType().Name;
    }
}
