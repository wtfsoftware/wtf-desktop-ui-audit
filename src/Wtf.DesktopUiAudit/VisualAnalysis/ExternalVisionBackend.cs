using System;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Wtf.DesktopUiAudit.VisualAnalysis;

public sealed class ExternalVisionBackend : IVisionBackend
{
    private readonly HttpClient _httpClient;
    private readonly string _endpointUrl;
    private readonly string _model;
    private readonly string? _apiKey;
    private readonly string _systemPrompt;
    private readonly int _timeoutSeconds;
    private readonly int _numCtx;
    private readonly int _maxTokens;
    private readonly bool _ownHttpClient;
    private bool _disposed;
    private bool _isReadyCache;
    private bool _readyChecked;
    private readonly object _lock = new();

    private const string Q = "\"";

    /// <summary>Answer returned when the request itself failed — distinct from a real empty answer.</summary>
    public const string AnalysisFailedMarker = "[Vision analysis failed]";

    public bool IsReady
    {
        get
        {
            if (_disposed) return false;
            if (_readyChecked) return _isReadyCache;
            lock (_lock)
            {
                if (_readyChecked) return _isReadyCache;
                _isReadyCache = CheckEndpointReachable();
                _readyChecked = true;
                return _isReadyCache;
            }
        }
    }

    public ExternalVisionBackend(
        string endpointUrl,
        string model,
        string? apiKey = null,
        string? systemPrompt = null,
        int timeoutSeconds = 30,
        int? numCtx = null,
        int? maxTokens = null,
        HttpClient? httpClient = null)
    {
    _endpointUrl = endpointUrl.TrimEnd('/');
        _model = model;
        _apiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey;
        _systemPrompt = string.IsNullOrWhiteSpace(systemPrompt)
            ? GetDefaultQaSystemPrompt()
            : systemPrompt;
        _timeoutSeconds = timeoutSeconds;
        _numCtx = numCtx ?? 4096;
        _maxTokens = maxTokens ?? 2048;
        if (httpClient != null)
        {
            _httpClient = httpClient;
            _ownHttpClient = false;
        }
        else
        {
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
            _ownHttpClient = true;
        }
        if (!string.IsNullOrWhiteSpace(_apiKey))
        {
            _httpClient.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _apiKey);
        }
    }

    public async Task<VisionAnalysisResult> DetectAsync(byte[] imageBytes, CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ExternalVisionBackend));
        var response = await SendGroundingRequestAsync(imageBytes, cancellationToken);
        return VisionAnalysisResult.ParseBoxesFromJson(response);
    }

    public async Task<string> QaAsync(byte[] imageBytes, CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ExternalVisionBackend));
        return await SendQaRequestAsync(imageBytes, cancellationToken);
    }

    public async Task<VisionAnalysisResult> AnalyzeAsync(
        byte[] imageBytes,
        VisionAnalyzeOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ExternalVisionBackend));
        var result = new VisionAnalysisResult();
        var question = options?.Question ?? "Analyze this UI screenshot for layout issues.";
        try
        {
            var answer = await SendQaRequestAsync(imageBytes, cancellationToken);
            result.Answer = answer;
            var boxes = VisionAnalysisResult.ParseBoxesFromJson(answer);
            result.Elements.AddRange(boxes.Elements);
        }
        catch
        {
            result.Answer = AnalysisFailedMarker;
        }
        return result;
    }

    private static string GetDefaultQaSystemPrompt()
    {
        return GetQaSystemPromptV2();
    }

    private static string GetQaSystemPromptV2()
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("You are a UI layout analyzer. Analyze this screenshot and return a JSON object with:");
        sb.AppendLine("{");
        sb.AppendLine("  " + Q + "issues" + Q + ": [");
        sb.AppendLine("    {");
        sb.AppendLine("      " + Q + "type" + Q + ": " + Q + "overlap|clipping|misalignment|color_contrast|accessibility" + Q + ",");
        sb.AppendLine("      " + Q + "controls" + Q + ": [" + Q + "Button1" + Q + ", " + Q + "TextBox1" + Q + "],");
        sb.AppendLine("      " + Q + "severity" + Q + ": " + Q + "error|warning|info" + Q + ",");
        sb.AppendLine("      " + Q + "detail" + Q + ": " + Q + "Brief description" + Q);
        sb.AppendLine("    }");
        sb.AppendLine("  ]");
        sb.AppendLine("}");
        sb.AppendLine("Rules:");
        sb.AppendLine("- Return ONLY JSON, no other text");
        sb.AppendLine("- Use WinForms control type names (Button, TextBox, Label, ComboBox, etc.)");
        sb.AppendLine("- " + Q + "overlap" + Q + " = bounding boxes of two or more controls overlap");
        sb.AppendLine("- " + Q + "clipping" + Q + " = control content extends beyond parent boundary");
        sb.AppendLine("- " + Q + "misalignment" + Q + " = controls not aligned to grid or each other");
        sb.AppendLine("- " + Q + "color_contrast" + Q + " = text/background contrast is too low");
        sb.AppendLine("- " + Q + "accessibility" + Q + " = missing label, tab order issue, small target");
        return sb.ToString();
    }

    private async Task<string> SendGroundingRequestAsync(byte[] imageBytes, CancellationToken cancellationToken)
    {
        var imageUri = BuildImageUri(imageBytes);
        var systemPrompt =
            "You are a UI element detector. Analyze this screenshot and return ALL visible UI elements" +
            " as a JSON array. Each element must have: label (string: Button, TextBox, Label, ComboBox," +
            " CheckBox, GroupBox, PictureBox, Panel, ListView, TreeView, ProgressBar, TabControl," +
            " RichTextBox, NumericUpDown, DateTimePicker, MenuStrip, ToolStrip, StatusStrip, Splitter," +
            " or Other), x1 (int), y1 (int), x2 (int), y2 (int), confidence (float 0.0-1.0)." +
            " Return ONLY the JSON array, no other text." +
            " Format: [" + Q + "label" + Q + ":" + Q + "Button" + Q + "," + Q + "x1" + Q + ":10," +
            Q + "y1" + Q + ":20," + Q + "x2" + Q + ":80," + Q + "y2" + Q + ":45," +
            Q + "confidence" + Q + ":0.95], ...";
        var json = BuildChatJson(systemPrompt,
            "Detect ALL UI elements in this screenshot. Return a JSON array of bounding boxes. Only detect actual UI controls, not decorative elements or background areas.",
            imageUri);
        return await SendRequestAsync(json, cancellationToken);
    }

    private async Task<string> SendQaRequestAsync(byte[] imageBytes, CancellationToken cancellationToken)
    {
        var imageUri = BuildImageUri(imageBytes);
        var json = BuildChatJson(_systemPrompt,
            "Analyze this UI screenshot for layout issues. Report overlapping elements, clipped text, misalignment, color problems, and accessibility issues. Return structured results.",
            imageUri);
        return await SendRequestAsync(json, cancellationToken);
    }

    private static string BuildImageUri(byte[] imageBytes)
    {
        return $"data:image/png;base64,{Convert.ToBase64String(imageBytes)}";
    }

    private string BuildChatJson(string systemPrompt, string userText, string imageUri)
    {
        object[] messages = new object[]
        {
            new { role = "system", content = (object)systemPrompt },
            new {
                role = "user",
                content = new object[]
                {
                    new { type = "text", text = userText },
                    new { type = "image_url", image_url = new { url = imageUri } }
                }
            }
        };
        return JsonSerializer.Serialize(new
        {
            model = _model,
            messages,
            max_tokens = _maxTokens,
            num_ctx = _numCtx,
            // greedy decode: identical screenshot must yield an identical verdict run to run
            temperature = 0.0f
        }, new JsonSerializerOptions { WriteIndented = false });
    }

    private async Task<string> SendRequestAsync(string json, CancellationToken cancellationToken)
    {
        var content = new StringContent(json, Encoding.UTF8, "application/json");
        HttpResponseMessage response;
        try
        {
            response = await _httpClient.PostAsync(_endpointUrl, content, cancellationToken);
        }
        catch (TaskCanceledException ex) when (ex.InnerException is TimeoutException)
        {
            throw new VisionBackendException($"Request to {_endpointUrl} timed out after {_timeoutSeconds} seconds.");
        }
        catch (HttpRequestException ex)
        {
            throw new VisionBackendException($"HTTP request failed: {ex.Message}");
        }
        if (!response.IsSuccessStatusCode)
        {
            var errorBody = await response.Content.ReadAsStringAsync(cancellationToken);
            throw new VisionBackendException(
                $"External vision API returned status {response.StatusCode} ({response.ReasonPhrase ?? ""}). Body: {errorBody}");
        }
        var jsonResponse = await response.Content.ReadAsStringAsync(cancellationToken);
        return ExtractContent(jsonResponse);
    }

    private static string ExtractContent(string jsonResponse)
    {
        using var doc = JsonDocument.Parse(jsonResponse);
        var root = doc.RootElement;
        if (root.TryGetProperty("choices", out JsonElement choices)
            && choices.ValueKind == JsonValueKind.Array
            && choices.GetArrayLength() > 0)
        {
            var choice = choices[0];
            if (choice.TryGetProperty("message", out JsonElement message)
                && message.TryGetProperty("content", out JsonElement content))
            {
                return content.GetString() ?? "[Empty response]";
            }
        }
        // No choices = a broken/foreign API response (e.g. the endpoint is not the full
        // chat-completions URL) — a failure, not an answer, so callers can report it.
        return AnalysisFailedMarker;
    }

    private bool CheckEndpointReachable()
    {
        try
        {
            var body = new
            {
                model = _model,
                messages = new[]
                {
                    new { role = "user", content = "Hi" }
                },
                max_tokens = 5,
                num_ctx = _numCtx
            };
            var json = JsonSerializer.Serialize(body, new JsonSerializerOptions
            {
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = _httpClient.PostAsync(_endpointUrl, content).GetAwaiter().GetResult();
            return response.StatusCode switch
            {
                System.Net.HttpStatusCode.OK => true,
                System.Net.HttpStatusCode.BadRequest => true,
                System.Net.HttpStatusCode.Unauthorized => true,
                _ => false
            };
        }
        catch
        {
            return false;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_ownHttpClient)
        {
            _httpClient.Dispose();
        }
    }
}
