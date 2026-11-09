using System.Drawing;
using System.Windows.Forms;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// Read-only context passed to every rule during Check().
/// Contains control snapshots, metadata, and extension data.
/// </summary>
public class RuleContext
{
    private readonly Dictionary<string, object?> _extensions;

    /// <summary>All visible control snapshots from the control walker.</summary>
    public IReadOnlyList<ControlRect> Controls { get; }

    /// <summary>Parent form/container size.</summary>
    public Size FormSize { get; }

    /// <summary>X DPI for the display.</summary>
    public float DpiX { get; }

    /// <summary>Y DPI for the display.</summary>
    public float DpiY { get; }

    /// <summary>Time in milliseconds it took to render the form layout.</summary>
    public int RenderTimeMs { get; }

    /// <summary>Access to the rule registry for cross-rule queries.</summary>
    public RuleRegistry Registry { get; }

    /// <summary>
    /// Extension data — key-value pairs passed between rules.
    /// Use for sharing metadata like screenshots, accessibility info, or performance metrics.
    /// </summary>
    public IReadOnlyDictionary<string, object?> Extensions => _extensions;

    /// <summary>
    /// Get or set extension data.
    /// </summary>
    public T? GetExtension<T>(string key, T? defaultValue = default)
    {
        if (!_extensions.TryGetValue(key, out var value))
            return defaultValue;

        if (value is T typed)
            return typed;

        return defaultValue;
    }

    public void SetExtension(string key, object? value)
    {
        _extensions[key] = value;
    }

    public RuleContext(
        IReadOnlyList<ControlRect> controls,
        Size formSize,
        float dpiX = 96f,
        float dpiY = 96f,
        int renderTimeMs = 0,
        RuleRegistry? registry = null)
    {
        Controls = controls;
        FormSize = formSize;
        DpiX = dpiX;
        DpiY = dpiY;
        RenderTimeMs = renderTimeMs;
        Registry = registry ?? new RuleRegistry();
        _extensions = new Dictionary<string, object?>();
    }
}
