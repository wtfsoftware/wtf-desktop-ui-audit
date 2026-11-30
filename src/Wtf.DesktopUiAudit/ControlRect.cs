using System.Drawing;
using System.Windows.Forms;

namespace Wtf.DesktopUiAudit;

/// <summary>
/// Snapshot of a control's geometry and layout properties.
/// </summary>
public sealed class ControlRect
{
    public string Name { get; }
    public string Type { get; }
    public Rectangle Bounds { get; }
    public Point Location { get; }
    public Size Size { get; }
    public DockStyle Dock { get; }
    public AnchorStyles Anchor { get; }
    public bool AutoSize { get; }
    public Padding Padding { get; }
    public bool Visible { get; }
    public bool Enabled { get; }
    public string? ParentName { get; }
    public string? ParentType { get; }
    public int Depth { get; }
    public int MarginLeft { get; }
    public int MarginTop { get; }
    public int MarginRight { get; }
    public int MarginBottom { get; }
    public string? Text { get; }
    public float FontSize { get; }
    public string? AccessibleName { get; }
    public string? AccessibleDescription { get; }
    public bool TabStop { get; }
    public Color? ForeColor { get; }
    public Color? BackColor { get; }

    /// <summary>Keyboard tab position (Control.TabIndex); -1 when unknown (older snapshots).</summary>
    public int TabIndex { get; }

    /// <summary>Font family name (Control.Font.Name); null when unknown.</summary>
    public string? FontFamily { get; }

    /// <summary>Bounds in form client-area coordinates — the coordinate space of
    /// CaptureForm screenshots and OCR regions. Equals Bounds for direct form children.</summary>
    public Rectangle AbsoluteBounds { get; }

    /// <summary>True for elements instantiated by a WPF control's own template (chrome).
    /// Their internal stacking/clipping is the library's design, not user layout, so
    /// sibling-overlap and clipping rules skip them. Always false for WinForms.</summary>
    public bool IsTemplateChrome { get; }

    public ControlRect(string name, string type, Rectangle bounds, Point location,
        Size size, DockStyle dock, AnchorStyles anchor, bool autoSize,
        Padding padding, int marginLeft, int marginTop, int marginRight, int marginBottom,
        bool visible, bool enabled, string? parentName, string? parentType, int depth,
        string? text = null, float fontSize = 0f, string? accessibleName = null,
        string? accessibleDescription = null, bool tabStop = true,
        Color? foreColor = null, Color? backColor = null,
        Rectangle? absoluteBounds = null, int tabIndex = -1, string? fontFamily = null,
        bool isTemplateChrome = false)
    {
        Name = name;
        Type = type;
        Bounds = bounds;
        Location = location;
        Size = size;
        Dock = dock;
        Anchor = anchor;
        AutoSize = autoSize;
        Padding = padding;
        MarginLeft = marginLeft;
        MarginTop = marginTop;
        MarginRight = marginRight;
        MarginBottom = marginBottom;
        Visible = visible;
        Enabled = enabled;
        ParentName = parentName;
        ParentType = parentType;
        Depth = depth;
        Text = text;
        FontSize = fontSize;
        AccessibleName = accessibleName;
        AccessibleDescription = accessibleDescription;
        TabStop = tabStop;
        ForeColor = foreColor;
        BackColor = backColor;
        AbsoluteBounds = absoluteBounds ?? bounds;
        IsTemplateChrome = isTemplateChrome;
        TabIndex = tabIndex;
        FontFamily = fontFamily;
    }
}
