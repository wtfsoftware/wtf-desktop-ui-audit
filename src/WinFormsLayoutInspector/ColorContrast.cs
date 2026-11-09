using System.Drawing;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// WCAG 2.2 color contrast calculations.
/// https://www.w3.org/WAI/WCAG22/Understanding/contrast-minimum
/// </summary>
public static class ColorContrast
{
    private const float WCAG_AA_NORMAL_TEXT = 4.5f;
    private const float WCAG_AA_LARGE_TEXT = 3.0f;
    private const float WCAG_AAA_NORMAL_TEXT = 7.0f;
    private const float WCAG_AAA_LARGE_TEXT = 4.5f;
    private const float WCAG_AA_GRAPHICS = 3.0f;
    private const float WCAG_AA_UI_COMPONENTS = 3.0f;

    private static readonly float[] _gammaTable = InitializeGammaTable();

    private static float[] InitializeGammaTable()
    {
        var table = new float[256];
        for (int i = 0; i <= 255; i++)
        {
            var sRGB = i / 255.0f;
            table[i] = sRGB <= 0.04045f
                ? sRGB / 12.92f
                : (float)Math.Pow((sRGB + 0.055f) / 1.055f, 2.4f);
        }
        return table;
    }

    /// <summary>
    /// Compute relative luminance per WCAG 2.2.
    /// </summary>
    public static float ComputeRelativeLuminance(Color color)
    {
        float r = _gammaTable[color.R];
        float g = _gammaTable[color.G];
        float b = _gammaTable[color.B];
        return 0.2126f * r + 0.7152f * g + 0.0722f * b;
    }

    /// <summary>
    /// Compute contrast ratio between two colors (1 to 21).
    /// </summary>
    public static float ComputeContrastRatio(Color foreground, Color background)
    {
        var lum1 = ComputeRelativeLuminance(foreground);
        var lum2 = ComputeRelativeLuminance(background);
        var lighter = Math.Max(lum1, lum2);
        var darker = Math.Min(lum1, lum2);
        return (lighter + 0.05f) / (darker + 0.05f);
    }

    /// <summary>
    /// Check WCAG AA compliance for normal text (4.5:1).
    /// </summary>
    public static bool PassesWcagAA_NormalText(Color foreground, Color background)
    {
        return ComputeContrastRatio(foreground, background) >= WCAG_AA_NORMAL_TEXT;
    }

    /// <summary>
    /// Check WCAG AA compliance for large text (3.0:1).
    /// Large text: 18pt bold or 24pt regular.
    /// </summary>
    public static bool PassesWcagAA_LargeText(Color foreground, Color background)
    {
        return ComputeContrastRatio(foreground, background) >= WCAG_AA_LARGE_TEXT;
    }

    /// <summary>
    /// Check WCAG AAA compliance for normal text (7.0:1).
    /// </summary>
    public static bool PassesWcagAAA_NormalText(Color foreground, Color background)
    {
        return ComputeContrastRatio(foreground, background) >= WCAG_AAA_NORMAL_TEXT;
    }

    /// <summary>
    /// Check WCAG AA compliance for UI components and graphics (3.0:1).
    /// </summary>
    public static bool PassesWcagAA_UIComponents(Color foreground, Color background)
    {
        return ComputeContrastRatio(foreground, background) >= WCAG_AA_GRAPHICS;
    }
}
