namespace Wtf.DesktopUiAudit.Reporters;

/// <summary>
/// Tool identity stamped into every machine-readable report. One source of truth so the
/// SARIF driver, the GitLab code-quality object and <c>report.json</c> can never disagree
/// about which tool produced a file, and the version always comes from the assembly that
/// built it (debugging a gate across projects is hopeless without it).
/// </summary>
public static class ToolInfo
{
    /// <summary>Command name and scanner-facing brand (kebab, like the web sibling).</summary>
    public const string Name = "wtf-desktop-ui-audit";

    /// <summary>Homepage a scanner can follow from a report.</summary>
    public const string Url = "https://github.com/wtfsoftware/wtf-desktop-ui-audit";

    /// <summary>Major.Minor.Build of the assembly that wrote the report.</summary>
    public static string Version { get; } =
        typeof(ToolInfo).Assembly.GetName().Version is { } v ? $"{v.Major}.{v.Minor}.{v.Build}" : "0.0.0";
}
