using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.VisualTree;
using AvaloniaRect = global::Avalonia.Rect;

namespace Wtf.DesktopUiAudit;

/// <summary>
/// Recursively walks an Avalonia visual tree and collects geometry snapshots.
/// Uses reflection to access Avalonia's property system safely.
/// </summary>
public static class AvaloniaWalker
{
    public static List<AvaloniaControlRect> Walk(Visual root)
    {
        var results = new List<AvaloniaControlRect>();
        if (root is null)
            return results;

        // Lay the root out itself. The old reflection targeted StyledElement, which has no
        // Measure (it lives on Layoutable), so it silently no-opped and unprepared callers
        // got empty reports. Re-measuring a prepared root at its DesiredSize is idempotent.
        if (root is Layoutable layoutable)
        {
            var desired = layoutable.DesiredSize;
            var constraint = desired.Width > 0 && desired.Height > 0
                ? desired
                : new Size(double.PositiveInfinity, double.PositiveInfinity);
            layoutable.Measure(constraint);
            layoutable.Arrange(new AvaloniaRect(0, 0, layoutable.DesiredSize.Width, layoutable.DesiredSize.Height));
        }

        AvaloniaRect rootRect = GetBounds(root);
        var scope = new WalkScope();
        WalkRecursive(root, results, 0, rootRect, KeyFor(root, scope), root.GetType().Name, scope);
        return results;
    }

    public static List<AvaloniaControlRect> Walk(Control root)
    {
        return Walk(root as Visual);
    }

    /// <summary>Per-walk identity scope: one unique key per element instance (Name or
    /// type name; duplicates get "#2", "#3", ...). Mirrors WpfWalker/ControlWalker —
    /// rules group siblings by ParentName, so per-instance keys keep unnamed containers
    /// in unrelated subtrees from merging into phantom sibling groups.</summary>
    private sealed class WalkScope
    {
        internal readonly Dictionary<Visual, string> Assigned = new();
        internal readonly HashSet<string> Used = new();
    }

    private static string KeyFor(Visual obj, WalkScope scope)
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

    private static void WalkRecursive(Visual parent, List<AvaloniaControlRect> results, int depth, AvaloniaRect parentAbsolute,
        string parentKey, string parentType, WalkScope scope)
    {
        var children = parent.GetVisualChildren().ToList();
        foreach (var child in children)
        {
            if (child is not Control childControl)
                continue;

            if (!childControl.IsVisible)
                continue;

            AvaloniaRect bounds = GetBounds(childControl);
            if (bounds.Width < 0.5 || bounds.Height < 0.5)
                continue;

            // KeyFor keeps the type-name fallback for readability but guarantees one
            // unique key per instance, so sibling grouping is per real container.
            string name = KeyFor(childControl, scope);
            string parentName = parentKey;
            string type = childControl.GetType().Name;
            // Chrome (template internals) never feeds sibling rules: in Avalonia a
            // template-generated control is exactly one with TemplatedParent set. The flag
            // must NOT be inherited down the visual tree - app content is routed THROUGH
            // template parts (PART_ContentPresenter), so inheritance marked whole views
            // as chrome and emptied rule input (red pin: AppContentUnderTemplatedPresenter).
            bool isTemplateChrome = childControl.TemplatedParent is not null;
            // Recorded Bounds stay parent-relative (AVAL003 reads child-at-origin);
            // AbsoluteBounds accumulates parent offsets into root space for L002 edges.
            var absolute = new AvaloniaRect(
                parentAbsolute.X + bounds.X,
                parentAbsolute.Y + bounds.Y,
                bounds.Width,
                bounds.Height);

            // FontSize/Padding live on TemplatedControl (the old reflection on Control found
            // nothing and always yielded the defaults); plain Controls have neither.
            TemplatedControl? templated = childControl as TemplatedControl;
            double fontSize = templated?.FontSize ?? 12.0;

            string? accessibleName = GetAvaAccessibleName(childControl);
            // Tip is the ToolTip.Tip attached property; there is no plain "ToolTip" property.
            string? toolTip = ToolTip.GetTip(childControl)?.ToString();

            double opacity = childControl.Opacity;
            bool isEnabled = childControl.IsEnabled;

            Canvas? canvasParent = parent as Canvas;
            double? canvasLeft = null;
            double? canvasTop = null;
            if (canvasParent is not null)
            {
                canvasLeft = Canvas.GetLeft(childControl);
                canvasTop = Canvas.GetTop(childControl);
            }

            Grid? gridParent = parent as Grid;
            GridLength? gridRow = null;
            GridLength? gridColumn = null;
            if (gridParent is not null)
            {
                gridRow = new GridLength(Grid.GetRow(childControl));
                gridColumn = new GridLength(Grid.GetColumn(childControl));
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
            if (parent.GetType().Name == "DockPanel")
            {
                var dockAttached = DockPanel.GetDock(childControl);
                dock = dockAttached;
            }

            Thickness margin = childControl.Margin;
            Thickness padding = templated?.Padding ?? new Thickness();

            results.Add(new AvaloniaControlRect(
                name,
                type,
                bounds,
                childControl.Bounds.Width,
                childControl.Bounds.Height,
                childControl.HorizontalAlignment,
                childControl.VerticalAlignment,
                margin,
                padding,
                childControl.IsVisible,
                isEnabled,
                parentName,
                parentType,
                depth,
                fontSize,
                accessibleName,
                toolTip,
                opacity,
                canvasParent,
                canvasLeft,
                canvasTop,
                gridRow,
                gridColumn,
                stackOrientation,
                dock,
                absoluteBounds: absolute,
                isTemplateChrome: isTemplateChrome));

            WalkRecursive(child, results, depth + 1, absolute, name, type, scope);
        }
    }

    private static AvaloniaRect GetBounds(Control element)
    {
        try
        {
            var parent = element.GetVisualParent();
            if (parent is not null)
            {
                // TransformToVisual is an extension method (type-bound reflection never
                // finds it) and may return null or throw for unrooted trees.
                if (element.TransformToVisual(parent) is { } matrix)
                {
                    var bounds = new AvaloniaRect(
                        matrix.M31,
                        matrix.M32,
                        element.Bounds.Width,
                        element.Bounds.Height);
                    if (bounds.Width > 0 && bounds.Height > 0)
                        return bounds;
                }
            }
        }
        catch
        {
        }

        // Fallback keeps Bounds.X/Y: that is the control's position within its parent,
        // dropping it would collapse every untransformed subtree to the origin.
        return new AvaloniaRect(element.Bounds.X, element.Bounds.Y, element.Bounds.Width, element.Bounds.Height);
    }

    private static AvaloniaRect GetBounds(Visual element)
    {
        if (element is Control ctrl)
            return GetBounds(ctrl);
        return new AvaloniaRect(0, 0, 0, 0);
    }

    private static string GetElementName(Visual obj)
    {
        if (obj is Control c && !string.IsNullOrEmpty(c.Name))
            return c.Name;
        return obj.GetType().Name;
    }

    private static string? GetAvaAccessibleName(Control control)
    {
        if (!string.IsNullOrEmpty(control.Name))
            return control.Name;

        try
        {
            var help = Avalonia.Automation.AutomationProperties.GetName(control);
            if (!string.IsNullOrEmpty(help))
                return help;
        }
        catch
        {
        }

        // Display text is a screen-reader name by itself (WPF parity: Control.Text);
        // without it every TextBlock label trips A11y002. Pinned in the cidpistart headless
        // harness, not unit tests: shortcut: bare-test processes have no IFontManagerImpl,
        // so text measurement (and this mapping) cannot run without booting a platform,
        // which would break every CheckControl thread-affinity test in the assembly.
        if (control is TextBlock text && !string.IsNullOrEmpty(text.Text))
            return text.Text;

        return null;
    }
}
