using System.Windows.Forms;

namespace Wtf.DesktopUiAudit;

/// <summary>
/// A render variant for matrix checks: emulate larger fonts (DPI/font-scale, F1),
/// inflated localized strings (pseudo-locale, F2) and RTL layout on a fresh form
/// before layout settles. <see cref="ContextLabel"/> is appended to every produced
/// RuleId so diff/baseline identity distinguishes variants (e.g. <c>L001@dpi=120</c>).
/// </summary>
public sealed class RenderOptions
{
    /// <summary>Font multiplier applied to every control (DPI 120 ≈ 1.25).</summary>
    public float FontScale { get; init; } = 1f;

    /// <summary>Inflate every non-empty Text ~40% to surface localization overflow.</summary>
    public bool PseudoLocale { get; init; }

    /// <summary>Render right-to-left (cascades to children).</summary>
    public bool RightToLeft { get; init; }

    /// <summary>Tag appended to RuleIds, e.g. "dpi=120;fs=1.5". Null disables tagging.</summary>
    public string? ContextLabel { get; init; }

    /// <summary>True when any variant or tagging is active.</summary>
    public bool IsIdentity => FontScale != 1f || PseudoLocale || RightToLeft || ContextLabel != null;

    /// <summary>
    /// Apply the variant to a freshly created form BEFORE it is first shown (Load/Shown
    /// fire on Visible=true and must observe the scaled fonts), so layout reacts.
    /// Fonts are two-pass: effective fonts are captured first, then assigned scaled,
    /// so controls inheriting their parent's font are never scaled twice.
    /// </summary>
    public void ApplyTo(Control root)
    {
        if (FontScale != 1f)
        {
            var controls = Flatten(root).ToList();
            var originalFonts = controls.Select(c => c.Font).ToList();
            for (int i = 0; i < controls.Count; i++)
                controls[i].Font = new Font(originalFonts[i].Name, originalFonts[i].Size * FontScale,
                    originalFonts[i].Style, originalFonts[i].Unit);
        }

        if (PseudoLocale)
            foreach (var c in Flatten(root))
                if (!string.IsNullOrEmpty(c.Text))
                    c.Text = PseudoText(c.Text);

        if (RightToLeft)
            root.RightToLeft = System.Windows.Forms.RightToLeft.Yes;
    }

    /// <summary>Pseudo-locale inflation: keep the original, pad ~40% inside brackets.</summary>
    public static string PseudoText(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;
        var extra = Math.Max(1, (int)(text.Length * 0.4));
        return "[" + text + new string('~', extra) + "]";
    }

    private static IEnumerable<Control> Flatten(Control c)
    {
        yield return c;
        foreach (Control child in c.Controls)
            foreach (var descendant in Flatten(child))
                yield return descendant;
    }
}
