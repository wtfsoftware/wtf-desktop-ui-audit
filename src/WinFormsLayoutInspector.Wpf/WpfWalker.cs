using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using SWRect = System.Windows.Rect;

namespace WinFormsLayoutInspector;

/// <summary>
/// Recursively walks a WPF visual tree and collects geometry snapshots.
/// </summary>
public static class WpfWalker
{
    public static List<WpfControlRect> Walk(UIElement root)
    {
        var results = new List<WpfControlRect>();
        if (root is null)
            return results;

        try
        {
            root.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            root.Arrange(new SWRect(root.DesiredSize));
        }
        catch
        {
            // Ignored if element is not yet measured
        }

        SWRect rootRect = GetBounds(root);
        WalkRecursive(root, results, 0, rootRect);
        return results;
    }

    public static List<WpfControlRect> Walk(FrameworkElement root)
    {
        return Walk(root as UIElement);
    }

    private static void WalkRecursive(DependencyObject parent, List<WpfControlRect> results, int depth, SWRect? parentBounds)
    {
        int childCount = VisualTreeHelper.GetChildrenCount(parent);
        for (int i = 0; i < childCount; i++)
        {
            DependencyObject child = VisualTreeHelper.GetChild(parent, i);
            if (child is not UIElement uiElement)
                continue;

            if (uiElement.Visibility != Visibility.Visible)
                continue;

            SWRect bounds = GetBounds(uiElement);
            if (bounds.IsEmpty || (bounds.Width < 0.5 || bounds.Height < 0.5))
                continue;

            FrameworkElement? fe = child as FrameworkElement;
            FrameworkContentElement? fce = child as FrameworkContentElement;
            string name = fe?.Name ?? fce?.Name ?? child.GetType().Name;
            string parentName = GetElementName(parent);
            string parentType = parent.GetType().Name;
            string type = child.GetType().Name;

            double fontSize = fe is not null ? TextElement.GetFontSize(fe) : 12.0;
            string? accessibleName = fe is not null ? System.Windows.Automation.AutomationProperties.GetName(fe) : null;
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
                fe?.HorizontalAlignment));

            WalkRecursive(child, results, depth + 1, bounds);
        }
    }

    private static SWRect GetBounds(UIElement element)
    {
        try
        {
            if (element is FrameworkElement fe)
            {
                var parent = GetParentUIElement(element);
                if (parent is not null)
                {
                    GeneralTransform? transform = element.TransformToAncestor(parent);
                    if (transform is not null)
                    {
                        SWRect bounds = transform.TransformBounds(new SWRect(0, 0, fe.ActualWidth, fe.ActualHeight));
                        if (!bounds.IsEmpty)
                            return bounds;
                    }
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

    private static UIElement? GetParentUIElement(UIElement element)
    {
        DependencyObject? parent = VisualTreeHelper.GetParent(element);
        return parent as UIElement;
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
