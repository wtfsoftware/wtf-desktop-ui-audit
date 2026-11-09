using Microsoft.CodeAnalysis;

namespace WinFormsLayoutInspector.CodeFix;

/// <summary>
/// Provider for Roslyn-based code fixes for a specific diagnostic rule.
/// </summary>
public interface ICodeFixProvider
{
    /// <summary>Diagnostic ID this provider handles (e.g. "WFL001").</summary>
    string FixId { get; }

    /// <summary>
    /// Try to produce a fixed source tree for the given diagnostics.
    /// Returns null when no fix is applicable.
    /// </summary>
    Task<Solution?> TryFixAsync(Solution solution, IEnumerable<Diagnostic> diagnostics, CancellationToken cancellationToken = default);
}
