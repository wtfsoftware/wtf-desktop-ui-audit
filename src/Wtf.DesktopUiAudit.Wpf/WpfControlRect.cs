using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using SWRect = System.Windows.Rect;

namespace Wtf.DesktopUiAudit;

/// <summary>
/// Snapshot of a WPF control's geometry and layout properties.
/// Used by WpfInspector to capture headless state for rule checking.
/// </summary>
public sealed class WpfControlRect
{
    public string Name { get; }
    public string Type { get; }
    public SWRect Bounds { get; }
    public double Width { get; }
    public double Height { get; }
    public HorizontalAlignment HorizontalAlignment { get; }
    public VerticalAlignment VerticalAlignment { get; }
    public Thickness Margin { get; }
    public Thickness Padding { get; }
    public bool Visibility { get; }
    public bool IsEnabled { get; }
    public bool IsVisible { get; }
    public string? ParentName { get; }
    public string? ParentType { get; }
    public int Depth { get; }
    public double FontSize { get; }
    public string? AccessibleName { get; }
    public string? ToolTip { get; }
    public double Opacity { get; }
    public Transform RenderTransform { get; }
    public Canvas? CanvasParent { get; }
    public double? CanvasLeft { get; }
    public double? CanvasTop { get; }
    public GridLength? GridRow { get; }
    public GridLength? GridColumn { get; }
    public StackPanelOrientation? StackPanelOrientation { get; }
    public Dock? Dock { get; }
    public HorizontalAlignment? WrapPanelAlignment { get; }

    /// <summary>True when the element was instantiated by a control's template (chrome);
    /// see <see cref="ControlRect.IsTemplateChrome"/>.</summary>
    public bool IsTemplateChrome { get; }

    public WpfControlRect(
        string name,
        string type,
        SWRect bounds,
        double width,
        double height,
        HorizontalAlignment horizontalAlignment,
        VerticalAlignment verticalAlignment,
        Thickness margin,
        Thickness padding,
        bool visibility,
        bool isEnabled,
        bool isVisible,
        string? parentName,
        string? parentType,
        int depth,
        double fontSize,
        string? accessibleName,
        string? toolTip,
        double opacity,
        Transform? renderTransform,
        Canvas? canvasParent,
        double? canvasLeft,
        double? canvasTop,
        GridLength? gridRow,
        GridLength? gridColumn,
        StackPanelOrientation? stackPanelOrientation,
        Dock? dock,
        HorizontalAlignment? wrapPanelAlignment,
        bool isTemplateChrome = false)
    {
        Name = name;
        Type = type;
        Bounds = bounds;
        Width = width;
        Height = height;
        HorizontalAlignment = horizontalAlignment;
        VerticalAlignment = verticalAlignment;
        Margin = margin;
        Padding = padding;
        Visibility = visibility;
        IsEnabled = isEnabled;
        IsVisible = isVisible;
        ParentName = parentName;
        ParentType = parentType;
        Depth = depth;
        FontSize = fontSize;
        AccessibleName = accessibleName;
        ToolTip = toolTip;
        Opacity = opacity;
        RenderTransform = renderTransform ?? Transform.Identity;
        CanvasParent = canvasParent;
        CanvasLeft = canvasLeft;
        CanvasTop = canvasTop;
        GridRow = gridRow;
        GridColumn = gridColumn;
        StackPanelOrientation = stackPanelOrientation;
        Dock = dock;
        WrapPanelAlignment = wrapPanelAlignment;
        IsTemplateChrome = isTemplateChrome;
    }
}

public enum StackPanelOrientation
{
    Horizontal = 0,
    Vertical = 1
}
