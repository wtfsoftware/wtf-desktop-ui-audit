namespace WinFormsLayoutInspector;

/// <summary>
/// Severity level for layout issues. AssertPass() fails on Error and Warning.
/// </summary>
public enum Severity
{
    /// <summary>Informational — does not affect pass/fail.</summary>
    Info = 0,
    /// <summary>Warning — reported but does not fail AssertPass() alone.</summary>
    Warning = 1,
    /// <summary>Error — AssertPass() fails when this is present.</summary>
    Error = 2,
}
