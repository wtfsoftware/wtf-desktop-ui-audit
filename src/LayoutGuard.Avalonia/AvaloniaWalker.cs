using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;
using AvaloniaRect = global::Avalonia.Rect;

namespace LayoutGuard;

/// <summary>
/// Recursively walks an Avalonia visual tree and collects geometry snapshots.
/// Uses reflection to access Avalonia's property system safely.
/// </summary>
public static class AvaloniaWalker
{
    private static readonly System.Reflection.PropertyInfo? _fontSizeProp;
    private static readonly System.Reflection.PropertyInfo? _paddingProp;
    private static readonly System.Reflection.PropertyInfo? _toolTipProp;
    private static readonly System.Reflection.MethodInfo? _measureMethod;
    private static readonly System.Reflection.PropertyInfo? _desiredSizeProp;
    private static readonly System.Reflection.MethodInfo? _arrangeMethod;

    static AvaloniaWalker()
    {
        var controlType = typeof(Control);
        _fontSizeProp = controlType.GetProperty("FontSize", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        _paddingProp = controlType.GetProperty("Padding", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        _toolTipProp = controlType.GetProperty("ToolTip", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);

        var styledType = typeof(StyledElement);
        _measureMethod = styledType.GetMethod("Measure", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        _desiredSizeProp = styledType.GetProperty("DesiredSize", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
        _arrangeMethod = styledType.GetMethod("Arrange", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
    }

    public static List<AvaloniaControlRect> Walk(Visual root)
    {
        var results = new List<AvaloniaControlRect>();
        if (root is null)
            return results;

        try
        {
            if (root is StyledElement styled)
            {
                if (_measureMethod != null)
                {
                    var desiredSize = _desiredSizeProp?.GetValue(styled);
                    var sizeParam = desiredSize ?? Avalonia.Size.Infinity;
                    _measureMethod.Invoke(styled, new object[] { sizeParam });
                }

                if (_desiredSizeProp != null && _arrangeMethod != null)
                {
                    var ds = _desiredSizeProp.GetValue(styled);
                    _arrangeMethod.Invoke(styled, new object[] { new AvaloniaRect(ds is Avalonia.Size s ? s : new Avalonia.Size(0, 0)) });
                }
            }
        }
        catch
        {
        }

        AvaloniaRect rootRect = GetBounds(root);
        var scope = new WalkScope();
        WalkRecursive(root, results, 0, rootRect, KeyFor(root, scope), root.GetType().Name, false, scope);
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
        string parentKey, string parentType, bool parentChrome, WalkScope scope)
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
            // Chrome (template internals) never feeds sibling rules: template-generated
            // controls carry TemplatedParent, and the flag is inherited below a chrome
            // ancestor. Same policy as WpfWalker.
            bool isTemplateChrome = parentChrome || childControl.TemplatedParent is not null;
            // Recorded Bounds stay parent-relative (AVAL003 reads child-at-origin);
            // AbsoluteBounds accumulates parent offsets into root space for L002 edges.
            var absolute = new AvaloniaRect(
                parentAbsolute.X + bounds.X,
                parentAbsolute.Y + bounds.Y,
                bounds.Width,
                bounds.Height);

            double fontSize = 12.0;
            try { fontSize = (_fontSizeProp?.GetValue(childControl) as double?) ?? 12.0; } catch { }

            string? accessibleName = GetAvaAccessibleName(childControl);
            string? toolTip = null;
            try { toolTip = (_toolTipProp?.GetValue(childControl) as object)?.ToString(); } catch { }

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
            Thickness padding = new Thickness();
            try { padding = (_paddingProp?.GetValue(childControl) as Thickness?) ?? new Thickness(); } catch { }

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

            WalkRecursive(child, results, depth + 1, absolute, name, type, isTemplateChrome, scope);
        }
    }

    private static AvaloniaRect GetBounds(Control element)
    {
        try
        {
            var parent = element.GetVisualParent();
            if (parent is not null)
            {
                var transformMethod = element.GetType().GetMethod("TransformToVisual", System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                if (transformMethod != null)
                {
                    var result = transformMethod.Invoke(element, new object[] { parent });
                    if (result is Avalonia.Matrix matrix)
                    {
                        AvaloniaRect bounds = new AvaloniaRect(
                            matrix.M31,
                            matrix.M32,
                            element.Bounds.Width,
                            element.Bounds.Height);
                        if (bounds.Width > 0 && bounds.Height > 0)
                            return bounds;
                    }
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

        return null;
    }
}
