using System.IO;
using System.Reflection;

namespace Wtf.DesktopUiAudit.Cli;

/// <summary>
/// <c>init --agents</c>: writes the managed instructions block into AGENTS.md (and into
/// CLAUDE.md when the project has one) and the
/// skill file into every known project-level skills directory (.claude, .opencode, .hermes —
/// all use the same SKILL.md convention). Harnesses without skills (Cursor, Codex) still
/// read the AGENTS.md block, which is the universal layer. The block lives between two
/// marker lines; anything outside them is never touched (same convention as the gitnexus block).
/// </summary>
internal static class AgentsBlock
{
    public const string Start = "<!-- wtf-desktop-ui-audit:start -->";
    public const string End = "<!-- wtf-desktop-ui-audit:end -->";

    /// <summary>Markers written before the 2.0.0 rename. A project still holding one has its
    /// block replaced in place, so upgrading never leaves two managed blocks in AGENTS.md.</summary>
    const string LegacyStart = "<!-- layoutguard:start -->";
    const string LegacyEnd = "<!-- layoutguard:end -->";

    /// <summary>Project-level skills directories of the supported harnesses.</summary>
    static readonly string[] SkillDirs =
    {
        Path.Combine(".claude", "skills"),   // Claude Code
        Path.Combine(".opencode", "skills"), // OpenCode V2
        Path.Combine(".hermes", "skills"),   // Hermes
    };

    /// <summary>Installs both files into <paramref name="root"/>; prints a line per file.</summary>
    public static int Install(string root)
    {
        UpdateManagedFile(Path.Combine(root, "AGENTS.md"));

        // CLAUDE.md (Claude Code's native file, read instead of AGENTS.md by older builds)
        // gets the same managed block - but only when the project already uses it.
        var claudePath = Path.Combine(root, "CLAUDE.md");
        if (File.Exists(claudePath))
            UpdateManagedFile(claudePath);

        var skill = ReadSkill();
        foreach (var dir in SkillDirs)
        {
            var skillPath = Path.Combine(root, dir, "wtf-desktop-ui-audit", "SKILL.md");
            Directory.CreateDirectory(Path.GetDirectoryName(skillPath)!);
            File.WriteAllText(skillPath, skill);
            Console.WriteLine($"Skill file written: {skillPath}");
        }
        return 0;
    }

    /// <summary>
    /// Replaces the managed block in one instructions file (created when absent); a stray
    /// start marker without its end pair is warned about - the fresh block is appended and
    /// the broken line is left for a human to delete.
    /// </summary>
    static void UpdateManagedFile(string path)
    {
        var existing = File.Exists(path) ? File.ReadAllText(path) : null;
        var stray = existing is not null
            && existing.Contains(Start, StringComparison.Ordinal)
            && !existing.Contains(End, StringComparison.Ordinal);
        if (stray)
            Console.Error.WriteLine($"Warning: {Path.GetFileName(path)} has a stray wtf-desktop-ui-audit start marker (no end marker).");

        File.WriteAllText(path, ReplaceOrAppend(existing ?? "", Block, existing));
        Console.WriteLine(existing is null
            ? $"Created {path}"
            : stray
                ? $"Updated {path} (fresh block APPENDED below the stray marker - delete the dangling marker line manually)"
                : $"Updated {path} (managed block between markers replaced)");
    }

    /// <summary>Replaces the marker-delimited block, or appends it when no pair exists.</summary>
    public static string ReplaceOrAppend(string existing, string block, string? source = null)
    {
        var reference = source ?? existing;
        var nl = reference.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        block = block.Replace("\r\n", "\n").Replace("\n", nl);

        var si = existing.IndexOf(Start, StringComparison.Ordinal);
        var ei = existing.IndexOf(End, StringComparison.Ordinal);
        if (si >= 0 && ei > si)
            return existing[..si] + block + existing[(ei + End.Length)..];
        var li = existing.IndexOf(LegacyStart, StringComparison.Ordinal);
        var le = existing.IndexOf(LegacyEnd, StringComparison.Ordinal);
        if (li >= 0 && le > li)
            return existing[..li] + block + existing[(le + LegacyEnd.Length)..];
        if (existing.Length == 0)
            return block + nl;
        return existing.TrimEnd('\r', '\n') + nl + nl + block + nl;
    }

    public static string Block =>
        Start + "\n" +
        "## wtf-desktop-ui-audit - layout verification loop\n" +
        "\n" +
        "After editing `*Form*.cs`, `*.Designer.cs`, or `*.xaml` in this app:\n" +
        "\n" +
        "1. Rebuild the target app (`dotnet build`).\n" +
        "2. `wtf-desktop-ui-audit check <app.dll> --format summary` - scope with `--form Foo,Bar` or `--changed`;\n" +
        "   `--format json` carries the agent-contract block (stable finding keys, counts, nextActions).\n" +
        "3. Mechanical fixes: `wtf-desktop-ui-audit fix <file-or-dir> --diff` first - it prints a unified diff\n" +
        "   and writes nothing until `--apply`; show the human the diff before applying.\n" +
        "4. Before committing: `wtf-desktop-ui-audit check <app.dll> --baseline .layoutguard/baseline.json`\n" +
        "   - exit 1 only on issues ADDED vs the baseline (first run captures it). With the\n" +
        "   `\"baseline\"` key in `.layoutguard.json`, a plain `check` gates automatically.\n" +
        "   After fixing errors, show the human the printed diff, then re-take with\n" +
        "   `--update-baseline --note \"<why this baseline change is intentional>\"` (every re-take is\n" +
        "   journaled with its sha256 to `baseline.log` next to the baseline).\n" +
        "\n" +
        "Notes: `--fail-on error` gates only on errors (default fails on any issue);\n" +
        "`wtf-desktop-ui-audit rules` maps every rule ID to its prescription; `wtf-desktop-ui-audit doctor`\n" +
        "diagnoses environment problems. If `.layoutguard.json` exists here, `wtf-desktop-ui-audit\n" +
        "check` is this repository's check command (it overrides stack defaults).\n" +
        End;

    /// <summary>skill/SKILL.md shipped as an embedded resource (logical name below).</summary>
    const string SkillResourceName = "Wtf.DesktopUiAudit.Cli.skill.SKILL.md";

    static string ReadSkill()
    {
        using var stream = typeof(AgentsBlock).Assembly.GetManifestResourceStream(SkillResourceName)
            ?? throw new InvalidOperationException($"Embedded skill file missing: {SkillResourceName}");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
