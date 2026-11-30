namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// Shared control-type and button-text classification for the UX convention
/// rules (and A11y001). WinForms defaults matter: PictureBox and ProgressBar
/// have TabStop=false by default, so they must not appear in "should tab" checks.
/// </summary>
internal static class UxTypes
{
    /// <summary>Types whose visual arrangement implies a reading order (A11y001, UX001).</summary>
    public static bool IsInteractive(string type) => type switch
    {
        "Button" or "TextBox" or "ComboBox" or "CheckBox" or "RadioButton" or "LinkLabel"
        or "ListBox" or "DataGridView" or "TreeView" or "TabControl" or "PictureBox"
        or "ProgressBar" or "DomainUpDown" or "CheckedListBox" => true,
        _ => false
    };

    /// <summary>Types the user expects to reach with Tab (UX003). Excludes the
    /// PictureBox/ProgressBar whose TabStop=false default is correct.</summary>
    public static bool ShouldTab(string type) => IsInteractive(type)
        && type != "PictureBox" && type != "ProgressBar";

    /// <summary>Types that resolve an "&amp;" mnemonic in their Text (UX002).
    /// TextBox-like controls show "&amp;" literally, so they are excluded.</summary>
    public static bool SupportsMnemonic(string type) => type switch
    {
        "Button" or "Label" or "CheckBox" or "RadioButton" or "GroupBox" or "LinkLabel"
        or "TabPage" => true,
        _ => false
    };

    /// <summary>First Alt-mnemonic letter in WinForms text, or null. "&&" is an
    /// escaped ampersand; a trailing "&amp;" has no mnemonic.</summary>
    public static char? Mnemonic(string? text)
    {
        if (string.IsNullOrEmpty(text)) return null;
        for (int i = 0; i < text!.Length - 1; i++)
        {
            if (text[i] != '&') continue;
            if (text[i + 1] == '&') { i++; continue; }
            return char.ToLowerInvariant(text[i + 1]);
        }
        return null;
    }

    private static readonly HashSet<string> AcceptWords =
        new(StringComparer.OrdinalIgnoreCase) { "OK", "Apply", "Save", "Yes" };
    private static readonly HashSet<string> CancelWords =
        new(StringComparer.OrdinalIgnoreCase) { "Cancel", "Close", "No" };

    /// <summary>Dialog-accept button text ("&amp;OK", " Save " → "OK"); mnemonic and
    /// whitespace are stripped before the word-set lookup.</summary>
    public static bool IsAcceptText(string? text) =>
        AcceptWords.Contains(NormalizeButton(text));
    public static bool IsCancelText(string? text) =>
        CancelWords.Contains(NormalizeButton(text));

    private static string NormalizeButton(string? text) =>
        (text ?? string.Empty).Replace("&", "").Trim();
}
