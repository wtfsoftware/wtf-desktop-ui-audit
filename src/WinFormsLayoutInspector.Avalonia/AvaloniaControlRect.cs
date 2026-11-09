using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using AvaloniaRect = global::Avalonia.Rect;

namespace WinFormsLayoutInspector;

/// <summary>
/// Snapshot of an Avalonia control's geometry and layout properties.
/// Used by AvaloniaInspector to capture headless state for rule checking.
/// </summary>
public sealed class AvaloniaControlRect
{
    public string Name { get; }
    public string Type { get; }
    public AvaloniaRect Bounds { get; }
    public double Width { get; }
    public double Height { get; }
    public HorizontalAlignment HorizontalAlignment { get; }
    public VerticalAlignment VerticalAlignment { get; }
    public Thickness Margin { get; }
    public Thickness Padding { get; }
    public bool IsVisible { get; }
    public bool IsEnabled { get; }
    public string? ParentName { get; }
    public string? ParentType { get; }
    public int Depth { get; }
    public double FontSize { get; }
    public string? AccessibleName { get; }
    public string? ToolTip { get; }
    public double Opacity { get; }

    public Canvas? CanvasParent { get; }
    public double? CanvasLeft { get; }
    public double? CanvasTop { get; }

    public GridLength? GridRow { get; }
    public GridLength? GridColumn { get; }
    public StackPanelOrientation? StackPanelOrientation { get; }
    public Dock? Dock { get; }

    public AvaloniaControlRect(
        string name,
        string type,
        AvaloniaRect bounds,
        double width,
        double height,
        HorizontalAlignment horizontalAlignment,
        VerticalAlignment verticalAlignment,
        Thickness margin,
        Thickness padding,
        bool isVisible,
        bool isEnabled,
        string? parentName,
        string? parentType,
        int depth,
        double fontSize,
        string? accessibleName,
        string? toolTip,
        double opacity,
        Canvas? canvasParent,
        double? canvasLeft,
        double? canvasTop,
        GridLength? gridRow,
        GridLength? gridColumn,
        StackPanelOrientation? stackPanelOrientation,
        Dock? dock)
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
        IsVisible = isVisible;
        IsEnabled = isEnabled;
        ParentName = parentName;
        ParentType = parentType;
        Depth = depth;
        FontSize = fontSize;
        AccessibleName = accessibleName;
        ToolTip = toolTip;
        Opacity = opacity;
        CanvasParent = canvasParent;
        CanvasLeft = canvasLeft;
        CanvasTop = canvasTop;
        GridRow = gridRow;
        GridColumn = gridColumn;
        StackPanelOrientation = stackPanelOrientation;
        Dock = dock;
    }
}

public enum StackPanelOrientation
{
    Horizontal = 0,
    Vertical = 1
}
