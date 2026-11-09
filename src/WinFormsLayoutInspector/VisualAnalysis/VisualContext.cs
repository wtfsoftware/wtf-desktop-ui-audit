using System.Drawing;
using System.Windows.Forms;

namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// Read-only context passed to visual analysis rules.
/// Contains the screenshot image and control metadata.
/// </summary>
public sealed class VisualContext
{
    public ScreenshotImage Screenshot { get; }
    public IReadOnlyList<ControlRect> Controls { get; }
    public Size FormSize { get; }
    public float DpiX { get; }
    public float DpiY { get; }
    public byte[] ScreenshotBytes { get; }
    public VisualAnalysisConfig Config { get; }

    public VisualContext(
        ScreenshotImage screenshot,
        IReadOnlyList<ControlRect> controls,
        Size formSize,
        float dpiX,
        float dpiY,
        byte[] screenshotBytes,
        VisualAnalysisConfig config)
    {
        Screenshot = screenshot;
        Controls = controls;
        FormSize = formSize;
        DpiX = dpiX;
        DpiY = dpiY;
        ScreenshotBytes = screenshotBytes;
        Config = config;
    }

    public ControlRect? FindControlByName(string name)
    {
        return Controls.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    public ControlRect? FindControlByType(string type)
    {
        return Controls.FirstOrDefault(c => string.Equals(c.Type, type, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyList<ControlRect> FindControlsByType(string type)
    {
        return Controls.Where(c => string.Equals(c.Type, type, StringComparison.OrdinalIgnoreCase)).ToList().AsReadOnly();
    }

    public bool ShouldIgnoreControl(ControlRect control)
    {
        if (Config.Ignores?.ControlNames?.Any(n => string.Equals(control.Name, n, StringComparison.OrdinalIgnoreCase)) == true)
            return true;
        if (Config.Ignores?.ControlTypes?.Any(t => string.Equals(control.Type, t, StringComparison.OrdinalIgnoreCase)) == true)
            return true;
        return false;
    }
}
