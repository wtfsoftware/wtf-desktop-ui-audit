namespace WinFormsLayoutInspector.VisualAnalysis;

public interface IVisionBackend : IDisposable
{
    bool IsReady { get; }

    Task<VisionAnalysisResult> DetectAsync(
        byte[] imageBytes,
        CancellationToken cancellationToken = default);

    Task<string> QaAsync(
        byte[] imageBytes,
        CancellationToken cancellationToken = default);

    Task<VisionAnalysisResult> AnalyzeAsync(
        byte[] imageBytes,
        VisionAnalyzeOptions? options = null,
        CancellationToken cancellationToken = default);
}

public sealed class VisionAnalysisResult
{
    public List<UiElement> Elements { get; } = new();
    public string? Answer { get; set; } = null;
    public bool HasGrounding => Elements.Count > 0;
    public bool HasAnswer => !string.IsNullOrEmpty(Answer);

    public static VisionAnalysisResult ParseBoxesFromJson(string json)
    {
        var result = new VisionAnalysisResult();
        if (string.IsNullOrWhiteSpace(json))
            return result;
        var jsonTrimmed = json.Trim();
        if (!jsonTrimmed.StartsWith("[") && !jsonTrimmed.StartsWith("{"))
            return result;
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(jsonTrimmed);
            var root = doc.RootElement;
            if (root.ValueKind == System.Text.Json.JsonValueKind.Array)
            {
                foreach (var element in root.EnumerateArray())
                {
                    var box = ParseSingleBox(element);
                    if (box != null)
                        result.Elements.Add(box);
                }
            }
            else if (root.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                var box = ParseSingleBox(root);
                if (box != null)
                    result.Elements.Add(box);
            }
        }
        catch { }
        return result;
    }

    private static UiElement? ParseSingleBox(System.Text.Json.JsonElement el)
    {
        UiElement? box = null;
        foreach (var prop in el.EnumerateObject())
        {
            var name = prop.Name.ToLowerInvariant();
            if (name == "label" || name == "class" || name == "type")
                box ??= new UiElement { Label = prop.Value.GetString() ?? "" };
            else if (name == "x1" || name == "xmin" || name == "left")
                box ??= new UiElement();
            if (name == "x1" || name == "xmin")
                { if (prop.Value.TryGetInt32(out var v)) box!.X1 = v; else if (prop.Value.TryGetDouble(out var d)) box!.X1 = (int)d; }
            if (name == "left")
                { if (prop.Value.TryGetInt32(out var v)) box!.X1 = v; }
            if (name == "y1" || name == "ymin" || name == "top")
                { if (prop.Value.TryGetInt32(out var v)) box!.Y1 = v; else if (prop.Value.TryGetDouble(out var d)) box!.Y1 = (int)d; }
            if (name == "top")
                { if (prop.Value.TryGetInt32(out var v)) box!.Y1 = v; }
            if (name == "x2" || name == "xmax" || name == "right")
                { if (prop.Value.TryGetInt32(out var v)) box!.X2 = v; else if (prop.Value.TryGetDouble(out var d)) box!.X2 = (int)d; }
            if (name == "right")
                { if (prop.Value.TryGetInt32(out var v)) box!.X2 = v; }
            if (name == "y2" || name == "ymax" || name == "bottom")
                { if (prop.Value.TryGetInt32(out var v)) box!.Y2 = v; else if (prop.Value.TryGetDouble(out var d)) box!.Y2 = (int)d; }
            if (name == "bottom")
                { if (prop.Value.TryGetInt32(out var v)) box!.Y2 = v; }
            if (name == "confidence" || name == "score" || name == "probability")
                { if (prop.Value.TryGetDouble(out var d)) box!.Confidence = (float)d; }
        }
        return box;
    }
}

public sealed class UiElement
{
    public string Label { get; set; } = "";
    public int X1 { get; set; }
    public int Y1 { get; set; }
    public int X2 { get; set; }
    public int Y2 { get; set; }
    public float Confidence { get; set; }
    public int XCenter => (X1 + X2) / 2;
    public int YCenter => (Y1 + Y2) / 2;
    public int Width => X2 - X1;
    public int Height => Y2 - Y1;
    public int Area => Width * Height;
}
