using Wtf.DesktopUiAudit.Rules;

namespace Wtf.DesktopUiAudit.Rules;

/// <summary>
/// UX002: MnemonicDuplicates — two mnemonic-bearing siblings in the same
/// container offering the same Alt+key; WinForms routes the key to whichever
/// comes first in tab order, so the other becomes unreachable by keyboard.
/// Mnemonics are scoped per container, so the check is per container.
/// </summary>
public class MnemonicDuplicatesRule : IRule
{
    public string RuleId => "UX002";
    public string RuleName => "MnemonicDuplicates";
    public Severity DefaultSeverity => Severity.Warning;
    public bool IsEnabled { get; set; } = true;
    public Severity? OverrideSeverity { get; set; }

    public IReadOnlyList<LayoutIssue> Check(RuleContext context)
    {
        return Check(context.Controls);
    }

    public static List<LayoutIssue> Check(IReadOnlyList<ControlRect> controls)
    {
        var issues = new List<LayoutIssue>();

        var withMnemonic = controls
            .Where(c => UxTypes.SupportsMnemonic(c.Type) && c.Visible && c.Enabled)
            .Select(c => (Control: c, Key: UxTypes.Mnemonic(c.Text)))
            .Where(x => x.Key.HasValue)
            .GroupBy(x => (Parent: x.Control.ParentName ?? "none", Letter: x.Key!.Value));

        foreach (var group in withMnemonic)
        {
            var holders = group.Select(g => g.Control).ToList();
            if (holders.Count < 2) continue;

            var names = string.Join(", ", holders.Select(h => h.Name));
            issues.Add(LayoutIssue.Create(
                ruleId: "UX002",
                ruleName: "MnemonicDuplicates",
                severity: Severity.Warning,
                controlName: holders[0].Name,
                controlType: holders[0].Type,
                detail: $"{names} all use Alt+{char.ToUpperInvariant(group.Key.Letter)} in '{group.Key.Parent}' — only the first in tab order receives it.",
                fixSuggestion: "Change one control's & mnemonic letter."));
        }

        return issues;
    }
}
