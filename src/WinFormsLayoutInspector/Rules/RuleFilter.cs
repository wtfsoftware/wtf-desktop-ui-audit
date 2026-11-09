using System.Text.RegularExpressions;

namespace WinFormsLayoutInspector.Rules;

/// <summary>
/// Pattern-based filter for rules. Supports include/exclude patterns.
/// Uses simple glob-style matching: "*" matches anything, "?" matches single char.
/// Patterns may be comma-separated lists, e.g. "L001,L002".
/// </summary>
/// <example>
/// <code>
/// var filter = new RuleFilter(includePattern: "L*", excludePattern: "L006");
/// // Includes: L001, L002, L003... Excludes: L006
///
/// var filter = new RuleFilter(includePattern: "A11y*", excludePattern: null);
/// // Includes: A11y001, A11y002...
///
/// var filter = new RuleFilter(includePattern: "L001,L002", excludePattern: "L00[67]");
/// // Includes: L001, L002. Excludes: L006, L007
/// </code>
/// </example>
public class RuleFilter
{
    private readonly string[]? _includePatterns;
    private readonly string[]? _excludePatterns;

    /// <summary>
    /// Creates a filter with include/exclude glob patterns (comma-separated lists allowed).
    /// Patterns use simple glob matching: "*" = anything, "?" = single char.
    /// </summary>
    public RuleFilter(string? includePattern = null, string? excludePattern = null)
    {
        _includePatterns = Split(includePattern);
        _excludePatterns = Split(excludePattern);
    }

    /// <summary>
    /// Creates a filter with exact rule IDs (no glob matching).
    /// </summary>
    public RuleFilter(IEnumerable<string> exactIncludeIds)
    {
        _includePatterns = exactIncludeIds.ToArray();
    }

    private static string[]? Split(string? pattern) =>
        string.IsNullOrEmpty(pattern)
            ? null
            : pattern.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>
    /// Checks whether a rule should pass the filter.
    /// A rule passes if it is NOT in the exclude list AND (is in the include list OR include list is empty).
    /// </summary>
    public bool IsIncluded(string ruleId)
    {
        if (_excludePatterns is not null && _excludePatterns.Any(p => MatchesPattern(ruleId, p)))
            return false;

        if (_includePatterns is not null)
            return _includePatterns.Any(p => MatchesPattern(ruleId, p));

        // No filter — everything passes
        return true;
    }

    private static bool MatchesPattern(string value, string pattern)
    {
        // Convert glob pattern to regex
        var regex = "^" + Regex.Escape(pattern)
            .Replace(@"\*", ".*")
            .Replace(@"\?", ".") + "$";

        return Regex.IsMatch(value, regex, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    }
}
