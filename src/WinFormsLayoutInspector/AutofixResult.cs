namespace WinFormsLayoutInspector;

/// <summary>
/// Result of an autofix operation.
/// </summary>
public sealed class AutofixResult
{
    /// <summary>True if the source was modified.</summary>
    public bool Applied { get; }

    /// <summary>The modified source code, or null if no changes were made.</summary>
    public string? NewSource { get; }

    /// <summary>Description of what was fixed.</summary>
    public string? Description { get; }

    /// <summary>True if manual review is recommended after the fix.</summary>
    public bool RequiresReview { get; }

    public AutofixResult(bool applied, string? newSource, string? description = null, bool requiresReview = false)
    {
        Applied = applied;
        NewSource = newSource;
        Description = description;
        RequiresReview = requiresReview;
    }

    public static AutofixResult NoChange() => new(false, null);
    public static AutofixResult AppliedFix(string description, string newSource) => new(true, newSource, description);
    public static AutofixResult ManualReview(string detail) => new(false, null, $"Manual fix required: {detail}", requiresReview: true);
}
