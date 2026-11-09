namespace WinFormsLayoutInspector.VisualAnalysis;

public sealed class VisionAnalyzeOptions
{
    public string? Question { get; set; }
    public string? Backend { get; set; }
    public int TimeoutSeconds { get; set; } = 30;
}
