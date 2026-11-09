using System;

namespace WinFormsLayoutInspector.VisualAnalysis;

public static class VisionBackendFactory
{
    public static IVisionBackend Create(VisionConfig config)
    {
        config.Validate();
        return new ExternalVisionBackend(
            endpointUrl: config.Endpoint!,
            model: config.Model!,
            apiKey: config.ApiKey,
            systemPrompt: config.SystemPrompt,
            timeoutSeconds: config.TimeoutSeconds,
            numCtx: config.NumCtx,
            maxTokens: config.MaxTokens);
    }

    public static (IVisionBackend? grounding, IVisionBackend? qa) CreateSplit(VisionConfig config)
    {
        IVisionBackend? grounding = null;
        IVisionBackend? qa = null;

        var ge = config.GetGroundingEndpoint();
        var gm = config.GetGroundingModel();
        var qe = config.GetQaEndpoint();
        var qm = config.GetQaModel();
        var qsp = config.GetQaSystemPrompt();

        if (config.Grounding.Enabled && !string.IsNullOrEmpty(ge) && !string.IsNullOrEmpty(gm))
            grounding = new ExternalVisionBackend(ge, gm, config.Grounding.ApiKey,
                timeoutSeconds: config.TimeoutSeconds,
                numCtx: config.Grounding.NumCtx,
                maxTokens: config.Grounding.MaxTokens);

        if (config.Qa.Enabled && !string.IsNullOrEmpty(qe) && !string.IsNullOrEmpty(qm))
            qa = new ExternalVisionBackend(qe, qm, config.Qa.ApiKey, qsp,
                timeoutSeconds: config.TimeoutSeconds,
                numCtx: config.Qa.NumCtx,
                maxTokens: config.Qa.MaxTokens);

        return (grounding, qa);
    }
}
