using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace WinFormsLayoutInspector.VisualAnalysis;

public sealed class VisualAnalysisConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = true;

    [JsonPropertyName("layer")]
    public string Layer { get; set; } = "heuristic";

    [JsonPropertyName("heuristic")]
    public HeuristicConfig? Heuristic { get; set; }

    [JsonPropertyName("vision")]
    public VisionConfig? Vision { get; set; }

    [JsonPropertyName("ignores")]
    public IgnoreConfig? Ignores { get; set; }

    [JsonPropertyName("auto_capture")]
    public bool AutoCapture { get; set; } = true;
}

public sealed class HeuristicConfig
{
    public double EmptyAreaRatio { get; set; } = 0.05;
    public int TextOverflowTolerance { get; set; } = 5;
    public double AlignmentStdDevThreshold { get; set; } = 10.0;
    public double ColorSaturationThreshold { get; set; } = 0.6;
    public double MinVisualDensity { get; set; } = 0.15;
    public int EdgeLowThreshold { get; set; } = 20;
    public int EdgeHighThreshold { get; set; } = 100;
    public double RegionGrowingThreshold { get; set; } = 15.0;
    public double ClippingMinAreaRatio { get; set; } = 0.005;
}

public sealed class VisionGroundingConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = false;

    [JsonPropertyName("endpoint")]
    public string? Endpoint { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("api_key")]
    public string? ApiKey { get; set; }

    [JsonPropertyName("num_ctx")]
    public int? NumCtx { get; set; }

    [JsonPropertyName("max_tokens")]
    public int? MaxTokens { get; set; }
}

public sealed class VisionQaConfig
{
    [JsonPropertyName("enabled")]
    public bool Enabled { get; set; } = false;

    [JsonPropertyName("endpoint")]
    public string? Endpoint { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("api_key")]
    public string? ApiKey { get; set; }

    [JsonPropertyName("system_prompt")]
    public string? SystemPrompt { get; set; }

    [JsonPropertyName("num_ctx")]
    public int? NumCtx { get; set; }

    [JsonPropertyName("max_tokens")]
    public int? MaxTokens { get; set; }
}

public sealed class VisionConfig
{
    [JsonPropertyName("backend")]
    public string Backend { get; set; } = "external";

    [JsonPropertyName("endpoint")]
    public string? Endpoint { get; set; }

    [JsonPropertyName("model")]
    public string? Model { get; set; }

    [JsonPropertyName("api_key")]
    public string? ApiKey { get; set; }

    [JsonPropertyName("system_prompt")]
    public string? SystemPrompt { get; set; }

    [JsonPropertyName("num_ctx")]
    public int? NumCtx { get; set; }

    [JsonPropertyName("max_tokens")]
    public int? MaxTokens { get; set; }

    [JsonPropertyName("timeout_seconds")]
    public int TimeoutSeconds { get; set; } = 30;

    [JsonPropertyName("grounding")]
    public VisionGroundingConfig Grounding { get; set; } = new();

    [JsonPropertyName("qa")]
    public VisionQaConfig Qa { get; set; } = new();

    [JsonPropertyName("questions")]
    public List<string> Questions { get; set; } = new()
    {
        "Are there any visually overlapping UI elements?",
        "Is any text cut off or partially hidden?",
        "Are the buttons and inputs visually aligned?",
        "Is the form visually balanced or very empty?",
        "Are there any colors that seem wrong or out of place?"
    };

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Grounding.Enabled)
        {
            var ge = Grounding.Endpoint ?? Endpoint;
            var gm = Grounding.Model ?? Model;
            if (string.IsNullOrWhiteSpace(ge))
                errors.Add("Grounding endpoint is required.");
            if (string.IsNullOrWhiteSpace(gm))
                errors.Add("Grounding model is required.");
        }
        if (Qa.Enabled)
        {
            var qe = Qa.Endpoint ?? Endpoint;
            var qm = Qa.Model ?? Model;
            if (string.IsNullOrWhiteSpace(qe))
                errors.Add("Qa endpoint is required.");
            if (string.IsNullOrWhiteSpace(qm))
                errors.Add("Qa model is required.");
        }
        if (TimeoutSeconds < 1)
            errors.Add("TimeoutSeconds must be at least 1.");
        if (TimeoutSeconds > 300)
            errors.Add("TimeoutSeconds exceeds 300 seconds — consider reducing.");
        return errors;
    }

    public string? GetGroundingEndpoint() => Grounding.Endpoint ?? Endpoint;
    public string? GetGroundingModel() => Grounding.Model ?? Model;
    public string? GetQaEndpoint() => Qa.Endpoint ?? Endpoint;
    public string? GetQaModel() => Qa.Model ?? Model;
    public string? GetQaSystemPrompt() => Qa.SystemPrompt ?? SystemPrompt;
}

public sealed class IgnoreConfig
{
    public List<string>? ControlNames { get; set; } = new();
    public List<string>? ControlTypes { get; set; } = new();
}
