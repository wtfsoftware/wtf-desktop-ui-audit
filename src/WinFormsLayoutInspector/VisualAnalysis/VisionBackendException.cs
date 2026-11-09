namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// Exception thrown when a vision backend operation fails.
/// Wraps both local model errors and remote API errors.
/// </summary>
public sealed class VisionBackendException : Exception
{
    public VisionBackendException(string message) : base(message) { }
    public VisionBackendException(string message, Exception inner) : base(message, inner) { }
}
