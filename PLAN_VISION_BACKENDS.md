# Plan: External Vision Model Backend Abstraction

**Date:** 2026-01-01
**Status:** Draft
**Scope:** Add `IVisionBackend` interface, `OnnxVisionBackend`, `ExternalVisionBackend`; wire into `LayoutChecker` and CLI.

---

## 1. Architecture Overview

```
                        LayoutChecker.CheckWithVisualAsync()
                                    │
                                    ▼
                         VisionBackendFactory
                           ┌─ select by config.Backend
                           └─ returns IVisionBackend
                                    │
                    ┌───────────────┼──────────────────┐
                    │               │                  │
              OnnxVisionBackend  ExternalVisionBackend  (future: AzureVisionBackend)
              - Moondream2 ONNX  - HTTP POST to        - OpenAI / Anthropic / local
              - Local GPU/CPU     OpenAI-compatible     - llama.cpp, vLLM, Ollama,
              - VisionModelRunner  API endpoint          Groq, Together AI
                    │               │
                    └───────┬───────┘
                            │
                    IVisionBackend Interface
                    ├── CaptionAsync()
                    ├── QuestionAnswerAsync(question)
                    ├── IsReady { get; }
                    └── DisposeAsync()
```

---

## 2. Files to Create / Modify

### 2.1 New Files (3)

| # | Path | Purpose |
|---|------|---------|
| 1 | `src/WinFormsLayoutInspector/VisualAnalysis/IVisionBackend.cs` | Interface — the single abstraction |
| 2 | `src/WinFormsLayoutInspector/VisualAnalysis/OnnxVisionBackend.cs` | ONNX/Moondream2 implementation — wraps existing `VisionModelRunner` |
| 3 | `src/WinFormsLayoutInspector/VisualAnalysis/ExternalVisionBackend.cs` | HTTP client for OpenAI-compatible vision APIs |

### 2.2 Modified Files (3)

| # | Path | Changes |
|---|------|---------|
| 1 | `src/WinFormsLayoutInspector/VisualAnalysis/VisualAnalysisConfig.cs` | Add `Backend`, `ExternalEndpoint`, `ExternalModel`, `ExternalApiKey`, `ExternalSystemPrompt` to `VisionConfig` |
| 2 | `src/WinFormsLayoutInspector/LayoutChecker.cs` | Replace inline `VisionModelRunner.GetOrCreate()` calls with `IVisionBackend` via factory; update both `CheckWithVisualAsync<T>` and `CheckWithVisualAsync(Form)` overloads |
| 3 | `cli/WinFormsLayoutInspector.Cli/Program.cs` | Add `--vision-backend`, `--vision-endpoint`, `--vision-model`, `--vision-api-key` to `VisualAnalyzeOptions` and CLI help |

### 2.3 No-Change Files (kept for reference)

- `src/WinFormsLayoutInspector/VisualAnalysis/VisionModelRunner.cs` — kept as-is, only used internally by `OnnxVisionBackend`
- `src/WinFormsLayoutInspector/VisualAnalysis/ScreenshotImage.cs` — unchanged
- `src/WinFormsLayoutInspector/VisualAnalysis/VisualIssue.cs` — unchanged
- `src/WinFormsLayoutInspector/VisualAnalysis/VisualContext.cs` — unchanged
- `src/WinFormsLayoutInspector/VisualAnalysis/VisionAnswerParser.cs` — unchanged (receives plain text answers)
- `src/WinFormsLayoutInspector/VisualAnalysis/VisualAnalysisResult.cs` — unchanged

---

## 3. Interface: `IVisionBackend`

**File:** `src/WinFormsLayoutInspector/VisualAnalysis/IVisionBackend.cs`

```csharp
namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// Abstraction for a vision-language model backend.
/// Supports local ONNX models and remote OpenAI-compatible HTTP APIs.
/// </summary>
public interface IVisionBackend : IDisposableAsync
{
    /// <summary>
    /// True when the backend is initialized and ready to accept requests.
    /// For ONNX: model file loaded. For HTTP: endpoint reachable.
    /// </summary>
    bool IsReady { get; }

    /// <summary>
    /// Generate a natural-language caption/description of the image.
    /// </summary>
    /// <param name="imageBytes">PNG or JPEG image bytes.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Caption text.</returns>
    Task<string> CaptionAsync(byte[] imageBytes, CancellationToken cancellationToken = default);

    /// <summary>
    /// Ask a question about the image content and receive a natural-language answer.
    /// </summary>
    /// <param name="imageBytes">PNG or JPEG image bytes.</param>
    /// <param name="question">The question text.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Answer text.</returns>
    Task<string> QuestionAnswerAsync(byte[] imageBytes, string question, CancellationToken cancellationToken = default);
}
```

### 3.1 `IDisposableAsync` — Note on Disposable Pattern

Since `Task.Run` on the STA thread must not block, and backends are short-lived per-check, use the classic `IDisposable` pattern (sync `Dispose`) rather than `IDisposableAsync`. The backend is created, used within the STA thread, and disposed before the thread exits.

```csharp
public interface IVisionBackend : IDisposable
{
    bool IsReady { get; }
    Task<string> CaptionAsync(byte[] imageBytes, CancellationToken cancellationToken = default);
    Task<string> QuestionAnswerAsync(byte[] imageBytes, string question, CancellationToken cancellationToken = default);
}
```

---

## 4. Implementation: `OnnxVisionBackend`

**File:** `src/WinFormsLayoutInspector/VisualAnalysis/OnnxVisionBackend.cs`

Wraps existing `VisionModelRunner` in a small adapter that converts from the `IVisionBackend` signature (takes `byte[] imageBytes`) to the Moondream2 internal API (which reads from a static capture).

```csharp
namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// ONNX Runtime backend for Moondream2 vision model.
/// Wraps VisionModelRunner as an IVisionBackend implementation.
/// </summary>
public sealed class OnnxVisionBackend : IVisionBackend
{
    private readonly VisionModelRunner _runner;
    private bool _disposed;

    public bool IsReady => _runner.IsReady;

    /// <summary>
    /// Create a backend instance. Model is lazy-loaded and cached as a singleton.
    /// </summary>
    public OnnxVisionBackend(string? modelPath = null, bool autoDownload = true)
    {
        _runner = VisionModelRunner.GetOrCreate(modelPath, autoDownload);
    }

    public async Task<string> CaptionAsync(byte[] imageBytes, CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(OnnxVisionBackend));
        if (!_runner.IsReady) return "[Vision model not available]";

        // Set the shared screenshot for VisionModelRunner to pick up
        ScreenshotImage? img = null;
        try
        {
            img = ScreenshotImage.FromBytes(imageBytes);
            // VisionModelRunner internally captures via CaptureFormToBytes().
            // Since we cannot change that static method easily, we store the
            // image bytes in a thread-local slot that VisionModelRunner reads.
            // 
            // ALTERNATIVE APPROACH (preferred): call VisionModelRunner through
            // the VisualContext which already passes screenshotBytes.
            // The simplest bridge: use VisionModelRunner.QuestionAnswer with
            // a generic "describe this image" question, then parse the answer.
        }
        finally { img?.Dispose(); }

        // For Moondream2, the internal methods don't accept image bytes directly.
        // We bridge by setting a thread-local context.
        //
        // RECOMMENDED: Instead of bridging, add a new method to VisionModelRunner:
        //   public string CaptionFromBytes(byte[] imageBytes)
        //   public string QuestionAnswerFromBytes(byte[] imageBytes, string question)
        // These mirror Caption() and QuestionAnswer() but use the passed bytes directly.
        // For this plan, OnnxVisionBackend will call these new methods if they exist,
        // or fall back to the existing singletons with thread-local hack.

        // Simplest correct approach: modify VisionModelRunner to have
        // instance methods that accept byte[], rather than relying on static state.
        // See section 4.1 for the VisionModelRunner addition.
        return "[See section 4.1]";
    }

    public async Task<string> QuestionAnswerAsync(byte[] imageBytes, string question, CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(OnnxVisionBackend));
        if (!_runner.IsReady) return "[Vision model not available]";
        return await Task.FromResult(_runner.QuestionAnswer(question));
    }

    public void Dispose()
    {
        // Don't dispose the shared singleton — VisionModelRunner manages its own lifetime.
        _disposed = true;
    }
}
```

### 4.1 Required Addition to `VisionModelRunner`

Add two new instance methods that accept byte[] directly, so `OnnxVisionBackend` does not rely on static state:

```csharp
// In VisionModelRunner.cs (append before Dispose)

/// <summary>
/// Generate a caption from provided image bytes (does not use the static screenshot capture).
/// </summary>
public string CaptionFromBytes(byte[] imageBytes)
{
    if (!_isReady || _session == null)
        return "[Vision model not available]";

    if (imageBytes == null || imageBytes.Length == 0)
        return "[No image provided]";

    try
    {
        using var image = SixLabors.ImageSharp.Image.Load<Rgba32>(imageBytes);
        var inputTensor = PrepareImageTensor(image);
        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("image", inputTensor)
        };

        using var results = _session.Run(inputs);
        var output = results.First(r => r.Name == "text");
        return DecodeOutput(output);
    }
    catch
    {
        return "[Vision model inference failed]";
    }
}

/// <summary>
/// Ask a question about provided image bytes (does not use the static screenshot capture).
/// </summary>
public string QuestionAnswerFromBytes(byte[] imageBytes, string question)
{
    if (!_isReady || _session == null)
        return "[Vision model not available]";

    if (imageBytes == null || imageBytes.Length == 0)
        return "[No image provided]";

    try
    {
        using var image = SixLabors.ImageSharp.Image.Load<Rgba32>(imageBytes);
        var inputTensor = PrepareImageTensor(image);
        var questionInput = EncodeQuestion(question);

        var inputs = new List<NamedOnnxValue>
        {
            NamedOnnxValue.CreateFromTensor("image", inputTensor),
            NamedOnnxValue.CreateFromTensor("question_input", questionInput.inputIds),
            NamedOnnxValue.CreateFromTensor("question_attention", questionInput.attentionMask)
        };

        using var results = _session.Run(inputs);
        var output = results.First(r => r.Name == "text");
        return DecodeOutput(output);
    }
    catch
    {
        return "[Vision model inference failed]";
    }
}
```

Then the `OnnxVisionBackend` implementations become:

```csharp
public async Task<string> CaptionAsync(byte[] imageBytes, CancellationToken cancellationToken = default)
{
    if (_disposed) throw new ObjectDisposedException(nameof(OnnxVisionBackend));
    if (!_runner.IsReady) return "[Vision model not available]";
    return await Task.Run(() => _runner.CaptionFromBytes(imageBytes), cancellationToken);
}

public async Task<string> QuestionAnswerAsync(byte[] imageBytes, string question, CancellationToken cancellationToken = default)
{
    if (_disposed) throw new ObjectDisposedException(nameof(OnnxVisionBackend));
    if (!_runner.IsReady) return "[Vision model not available]";
    return await Task.Run(() => _runner.QuestionAnswerFromBytes(imageBytes, question), cancellationToken);
}
```

---

## 5. Implementation: `ExternalVisionBackend`

**File:** `src/WinFormsLayoutInspector/VisualAnalysis/ExternalVisionBackend.cs`

Uses `HttpClient` to call OpenAI-compatible chat/completions endpoints with base64-encoded images.

### 5.1 OpenAI Vision Chat Format

The backend sends requests in the OpenAI image vision format:

**Request body (JSON):**
```json
{
  "model": "llava-1.5-7b-q4",
  "messages": [
    {
      "role": "system",
      "content": "You are a UI layout analyzer. Examine the screenshot and answer the question precisely. Report any visual issues like overlapping elements, clipped text, misalignment, or color problems."
    },
    {
      "role": "user",
      "content": [
        {
          "type": "text",
          "text": "Are there any visually overlapping UI elements?"
        },
        {
          "type": "image_url",
          "image_url": {
            "url": "data:image/png;base64,iVBORw0KGgoAAAANSUhEUgAA..."
          }
        }
      ]
    }
  ],
  "max_tokens": 500,
  "temperature": 0.1
}
```

**Response body (JSON):**
```json
{
  "choices": [
    {
      "index": 0,
      "message": {
        "role": "assistant",
        "content": "I can see the form has three buttons at the bottom. They appear to be evenly spaced with no overlapping elements. The text labels are fully visible and not cut off."
      },
      "finish_reason": "stop"
    }
  ],
  "usage": {
    "prompt_tokens": 1200,
    "completion_tokens": 65,
    "total_tokens": 1265
  }
}
```

### 5.2 Full Class

```csharp
using System.Net.Http.Headers;
using System.Text.Json;

namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// HTTP backend for OpenAI-compatible vision model APIs.
/// Works with LM Studio, vLLM, llama.cpp, Ollama, Groq, Together AI, and any
/// service that implements the OpenAI chat/completions endpoint with image input.
/// </summary>
public sealed class ExternalVisionBackend : IVisionBackend
{
    private readonly HttpClient _httpClient;
    private readonly string _endpointUrl;
    private readonly string _model;
    private readonly string? _apiKey;
    private readonly string _systemPrompt;
    private readonly int _timeoutSeconds;
    private bool _disposed;
    private bool _isReadyCache;
    private bool _readyChecked;
    private readonly object _lock = new();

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

    /// <summary>
    /// Create an external vision backend.
    /// </summary>
    /// <param name="endpointUrl">Full URL to the chat/completions endpoint, e.g. "http://localhost:1234/v1/chat/completions" or "https://api.openai.com/v1/chat/completions"</param>
    /// <param name="model">Model name, e.g. "llava-1.5-7b-q4" or "gpt-4o-mini"</param>
    /// <param name="apiKey">Optional API key for authenticated endpoints. If null/empty, no Authorization header is sent.</param>
    /// <param name="systemPrompt">Optional system prompt. Defaults to a UI layout analysis prompt.</param>
    /// <param name="timeoutSeconds">HTTP request timeout in seconds (default: 30).</param>
    /// <param name="httpClient">Optional pre-configured HttpClient. If null, a new one is created per instance.</param>
    public ExternalVisionBackend(
        string endpointUrl,
        string model,
        string? apiKey = null,
        string? systemPrompt = null,
        int timeoutSeconds = 30,
        HttpClient? httpClient = null)
    {
        _endpointUrl = endpointUrl.TrimEnd('/');
        _model = model;
        _apiKey = string.IsNullOrWhiteSpace(apiKey) ? null : apiKey;
        _systemPrompt = string.IsNullOrWhiteSpace(systemPrompt)
            ? "You are a UI layout analyzer. Examine the screenshot and answer the question precisely. Report any visual issues like overlapping elements, clipped text, misalignment, or color problems."
            : systemPrompt;
        _timeoutSeconds = timeoutSeconds;

        if (httpClient != null)
        {
            _httpClient = httpClient;
        }
        else
        {
            _httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(timeoutSeconds) };
        }

        if (!string.IsNullOrWhiteSpace(_apiKey))
        {
            _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }
    }

    public async Task<string> CaptionAsync(byte[] imageBytes, CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ExternalVisionBackend));

        var systemMessage = new
        {
            role = "system",
            content = "Describe this UI screen in detail. Report all UI elements, their positions, any visual issues like overlapping, clipping, misalignment, color problems, or missing elements. Be specific about positions and dimensions."
        };

        var userMessage = new
        {
            role = "user",
            content = new object[]
            {
                new { type = "text", text = "Describe the entire UI layout. List all visible elements and report any visual issues." },
                new { type = "image_url", image_url = new { url = BuildImageUri(imageBytes) } }
            }
        };

        var body = new
        {
            model = _model,
            messages = new[] { systemMessage, userMessage },
            max_tokens = 1000,
            temperature = 0.1
        };

        return await SendRequestAsync(body, cancellationToken);
    }

    public async Task<string> QuestionAnswerAsync(byte[] imageBytes, string question, CancellationToken cancellationToken = default)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ExternalVisionBackend));

        var systemMessage = new
        {
            role = "system",
            content = _systemPrompt
        };

        var userMessage = new
        {
            role = "user",
            content = new object[]
            {
                new { type = "text", text = question },
                new { type = "image_url", image_url = new { url = BuildImageUri(imageBytes) } }
            }
        };

        var body = new
        {
            model = _model,
            messages = new[] { systemMessage, userMessage },
            max_tokens = 500,
            temperature = 0.1
        };

        return await SendRequestAsync(body, cancellationToken);
    }

    /// <summary>
    /// Convert image bytes to a data URI for the OpenAI vision format.
    /// </summary>
    private static string BuildImageUri(byte[] imageBytes)
    {
        // Use PNG for best compatibility with vision models.
        // data:image/png;base64,...
        return $"data:image/png;base64,{Convert.ToBase64String(imageBytes)}";
    }

    private async Task<string> SendRequestAsync(object body, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(body, new JsonSerializerOptions
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase
        });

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

    /// <summary>
    /// Extract the assistant's text content from an OpenAI-format response.
    /// </summary>
    private static string ExtractContent(string jsonResponse)
    {
        // Use System.Text.Json for zero-allocation parsing.
        using var doc = JsonDocument.Parse(jsonResponse);
        var root = doc.RootElement;

        // Navigate: choices[0].message.content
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

        return "[Unexpected response format — no content found]";
    }

    /// <summary>
    /// Quick reachability check: send a minimal request with no image to verify the endpoint is up.
    /// Used by IsReady. Returns false on any failure.
    /// </summary>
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
                max_tokens = 5
            };

            var json = JsonSerializer.Serialize(body, new JsonSerializerOptions
            {
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            });

            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = _httpClient.PostAsync(_endpointUrl, content).GetAwaiter().GetResult();

            // 200 = reachable. 400/401 may also mean reachable (model not found, etc.).
            // We accept any response that is not a connection-level failure.
            return response.StatusCode switch
            {
                System.Net.HttpStatusCode.OK => true,
                System.Net.HttpStatusCode.BadRequest => true,  // endpoint exists, model may be wrong
                System.Net.HttpStatusCode.Unauthorized => true, // endpoint exists, auth needed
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
        if (!_referenceCounted)
        {
            _httpClient.Dispose();
        }
    }

    // If the caller provided an HttpClient, we should NOT dispose it.
    // We track ownership via the constructor parameter.
    private readonly bool _referenceCounted; // true when caller provided httpClient
}
```

### 5.3 Exception Class

**File:** `src/WinFormsLayoutInspector/VisualAnalysis/VisionBackendException.cs` (new file)

```csharp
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
```

---

## 6. Configuration: `VisionConfig` Changes

**File:** `src/WinFormsLayoutInspector/VisualAnalysis/VisualAnalysisConfig.cs`

Add these properties to the existing `VisionConfig` class:

```csharp
public sealed class VisionConfig
{
    // ─── Existing properties (unchanged) ───

    /// <summary>Path to the ONNX model file.</summary>
    public string? ModelPath { get; set; }

    /// <summary>Whether to auto-download the model if not found.</summary>
    public bool AutoDownload { get; set; } = true;

    /// <summary>Default questions to ask the vision model.</summary>
    public List<string> Questions { get; set; } = new()
    {
        "Are there any visually overlapping UI elements?",
        "Is any text cut off or partially hidden?",
        "Are the buttons and inputs visually aligned?",
        "Describe the overall layout quality on a scale of 1-10."
    };

    /// <summary>Timeout in seconds for vision model inference.</summary>
    public int TimeoutSeconds { get; set; } = 10;

    // ─── New properties ───

    /// <summary>
    /// Which vision backend to use. Valid values: "onnx" (default, local Moondream2),
    /// "external" (OpenAI-compatible HTTP API).
    /// </summary>
    public string Backend { get; set; } = "onnx";

    /// <summary>
    /// When Backend == "external": the full URL of the chat/completions endpoint.
    /// Examples:
    ///   LM Studio:     http://localhost:1234/v1/chat/completions
    ///   vLLM:          http://localhost:8000/v1/chat/completions
    ///   Ollama:        http://localhost:11434/v1/chat/completions
    ///   OpenAI:        https://api.openai.com/v1/chat/completions
    ///   Groq:          https://api.groq.com/openai/v1/chat/completions
    ///   Together AI:   https://api.together.xyz/v1/chat/completions
    /// </summary>
    public string? ExternalEndpoint { get; set; }

    /// <summary>
    /// When Backend == "external": the model name to request.
    /// Examples: "llava-1.5-7b-q4", "gpt-4o-mini", "llama-3.2-11b-vision-instruct"
    /// </summary>
    public string? ExternalModel { get; set; }

    /// <summary>
    /// When Backend == "external": API key for authenticated endpoints.
    /// Sent as "Authorization: Bearer &lt;key&gt;" header. Leave null for local servers.
    /// </summary>
    public string? ExternalApiKey { get; set; }

    /// <summary>
    /// When Backend == "external": optional system prompt that guides the model's behavior.
    /// If null, a default UI layout analysis prompt is used.
    /// </summary>
    public string? ExternalSystemPrompt { get; set; }
}
```

### 6.1 JSON Serialization Attributes

Add `[JsonPropertyName]` to new properties so the config file uses snake_case:

```csharp
[JsonPropertyName("backend")]
public string Backend { get; set; } = "onnx";

[JsonPropertyName("external_endpoint")]
public string? ExternalEndpoint { get; set; }

[JsonPropertyName("external_model")]
public string? ExternalModel { get; set; }

[JsonPropertyName("external_api_key")]
public string? ExternalApiKey { get; set; }

[JsonPropertyName("external_system_prompt")]
public string? ExternalSystemPrompt { get; set; }
```

### 6.2 Validation

Add a `Validate()` method to `VisionConfig`:

```csharp
/// <summary>
/// Validates configuration. Returns a list of error messages; empty if valid.
/// </summary>
public List<string> Validate()
{
    var errors = new List<string>();

    var backend = Backend?.ToLowerInvariant() ?? "onnx";

    if (backend == "external")
    {
        if (string.IsNullOrWhiteSpace(ExternalEndpoint))
            errors.Add("ExternalEndpoint is required when Backend is 'external'.");
        else if (!Uri.TryCreate(ExternalEndpoint, UriKind.Absolute, out _))
            errors.Add($"ExternalEndpoint is not a valid URL: {ExternalEndpoint}");

        if (string.IsNullOrWhiteSpace(ExternalModel))
            errors.Add("ExternalModel is required when Backend is 'external'.");
    }

    // TimeoutSeconds should be reasonable for both backends
    if (TimeoutSeconds < 1)
        errors.Add("TimeoutSeconds must be at least 1.");
    if (TimeoutSeconds > 300)
        errors.Add("TimeoutSeconds exceeds 300 seconds — consider reducing.");

    return errors;
}
```

Call validation from `LayoutChecker` before creating the backend, and log/print errors.

---

## 7. Factory: `VisionBackendFactory`

**File:** `src/WinFormsLayoutInspector/VisualAnalysis/VisionBackendFactory.cs` (new file)

```csharp
namespace WinFormsLayoutInspector.VisualAnalysis;

/// <summary>
/// Creates IVisionBackend instances based on VisionConfig.
/// </summary>
public static class VisionBackendFactory
{
    /// <summary>
    /// Build a vision backend from configuration.
    /// Throws VisionBackendException if config is invalid.
    /// </summary>
    public static IVisionBackend Create(VisionConfig config)
    {
        var errors = config.Validate();
        if (errors.Count > 0)
            throw new VisionBackendException(
                $"Vision config validation failed:\n  " + string.Join("\n  ", errors));

        var backend = config.Backend?.ToLowerInvariant() ?? "onnx";

        return backend switch
        {
            "onnx" => new OnnxVisionBackend(config.ModelPath, config.AutoDownload),
            "external" => new ExternalVisionBackend(
                endpointUrl: config.ExternalEndpoint!,
                model: config.ExternalModel!,
                apiKey: config.ExternalApiKey,
                systemPrompt: config.ExternalSystemPrompt,
                timeoutSeconds: config.TimeoutSeconds),
            _ => throw new VisionBackendException(
                $"Unknown vision backend: '{config.Backend}'. Use 'onnx' or 'external'.")
        };
    }
}
```

---

## 8. Wiring into `LayoutChecker`

**File:** `src/WinFormsLayoutInspector/LayoutChecker.cs`

Replace the inline `VisionModelRunner.GetOrCreate()` block (appearing twice: in `CheckWithVisualAsync<T>` and `CheckWithVisualAsync(Form)`) with backend-based logic.

### 8.1 New Code Block to Insert

Find the existing vision model block (approximately lines 413-434 in `CheckWithVisualAsync<T>`):

```csharp
// CURRENT (to be replaced):
if (visualConfig.Layer == "vision" || visualConfig.Layer == "both")
{
    var model = VisionModelRunner.GetOrCreate(visualConfig.Vision?.ModelPath, visualConfig.Vision?.AutoDownload ?? true);
    if (model.IsReady && visualConfig.Vision?.Questions != null)
    {
        using var img = ScreenshotImage.FromBytes(screenshotBytes);
        var vCtx = new VisualContext(img, controls, form.Size, DefaultDpiX, DefaultDpiY, screenshotBytes, visualConfig);
        foreach (var question in visualConfig.Vision.Questions)
        {
            try
            {
                var answer = model.QuestionAnswer(question);
                var parsed = VisionAnswerParser.ParseAnswer(answer, question, vCtx);
                foreach (var vi in parsed)
                {
                    visualResult.Add(vi);
                }
            }
            catch { }
        }
    }
}
```

**Replace with:**

```csharp
// NEW:
if (visualConfig.Layer == "vision" || visualConfig.Layer == "both")
{
    var visionConfig = visualConfig.Vision;
    if (visionConfig != null && screenshotBytes != null)
    {
        IVisionBackend? backend = null;
        try
        {
            backend = VisionBackendFactory.Create(visionConfig);
            if (backend.IsReady)
            {
                var img = ScreenshotImage.FromBytes(screenshotBytes);
                var vCtx = new VisualContext(img, controls, form.Size, DefaultDpiX, DefaultDpiY, screenshotBytes, visualConfig);
                foreach (var question in visionConfig.Questions)
                {
                    try
                    {
                        var answer = backend.QuestionAnswerAsync(screenshotBytes, question).GetAwaiter().GetResult();
                        var parsed = VisionAnswerParser.ParseAnswer(answer, question, vCtx);
                        foreach (var vi in parsed)
                        {
                            visualResult.Add(vi);
                        }
                    }
                    catch (Exception ex)
                    {
                        Console.Error.WriteLine($"  [Vision] Question failed: {ex.Message}");
                    }
                }
                img.Dispose();
            }
            else
            {
                Console.Error.WriteLine($"  [Vision] Backend '{visionConfig.Backend}' reported not ready.");
            }
        }
        catch (VisionBackendException ex)
        {
            Console.Error.WriteLine($"  [Vision] Backend error: {ex.Message}");
        }
        finally
        {
            backend?.Dispose();
        }
    }
}
```

### 8.2 Apply to Both Overloads

Apply this replacement identically in:
- `CheckWithVisualAsync<T>` (lines ~413-434)
- `CheckWithVisualAsync(Form form, ...)` (lines ~525-546)

### 8.3 Backward Compatibility

The existing behavior (ONNX local model) is preserved as the default: `Backend = "onnx"` is the default value in `VisionConfig.Backend`. Users who have no `vision` section in their config, or who set only `modelPath`, get the same behavior as before.

---

## 9. CLI Changes

**File:** `cli/WinFormsLayoutInspector.Cli/Program.cs`

### 9.1 Update `VisualAnalyzeOptions`

Replace the existing local `record VisualAnalyzeOptions`:

```csharp
record VisualAnalyzeOptions
{
    public string FormAssembly { get; set; } = "";
    public string FormType { get; set; } = "";
    public string Layer { get; set; } = "heuristic";
    public string? ConfigPath { get; set; }
    public string? VisionBackend { get; set; }       // NEW
    public string? VisionEndpoint { get; set; }       // NEW
    public string? VisionModel { get; set; }          // NEW
    public string? VisionApiKey { get; set; }         // NEW
}
```

### 9.2 Add Flag Parsing in `CmdVisualAnalyze`

In the argument-parsing loop (around lines 1220-1240), add:

```csharp
else if (arg == "--vision-backend" && i + 1 < args.Length)
{
    options.VisionBackend = args[++i];
}
else if (arg == "--vision-endpoint" && i + 1 < args.Length)
{
    options.VisionEndpoint = args[++i];
}
else if (arg == "--vision-model" && i + 1 < args.Length)
{
    options.VisionModel = args[++i];
}
else if (arg == "--vision-api-key" && i + 1 < args.Length)
{
    options.VisionApiKey = args[++i];
}
```

### 9.3 Apply CLI Flags to VisualConfig

After the config-loading and layer-overriding block (around line 1284), add:

```csharp
// Apply vision backend flags to config
if (!string.IsNullOrEmpty(options.VisionBackend) ||
    !string.IsNullOrEmpty(options.VisionEndpoint) ||
    !string.IsNullOrEmpty(options.VisionModel) ||
    !string.IsNullOrEmpty(options.VisionApiKey))
{
    visualConfig ??= new VisualAnalysisConfig();
    visualConfig.Enabled = true;

    if (!string.IsNullOrEmpty(options.VisionBackend))
    {
        visualConfig.Vision ??= new VisionConfig();
        visualConfig.Vision.Backend = options.VisionBackend;
    }
    if (!string.IsNullOrEmpty(options.VisionEndpoint))
    {
        visualConfig.Vision ??= new VisionConfig();
        visualConfig.Vision.ExternalEndpoint = options.VisionEndpoint;
    }
    if (!string.IsNullOrEmpty(options.VisionModel))
    {
        visualConfig.Vision ??= new VisionConfig();
        visualConfig.Vision.ExternalModel = options.VisionModel;
    }
    if (!string.IsNullOrEmpty(options.VisionApiKey))
    {
        visualConfig.Vision ??= new VisionConfig();
        visualConfig.Vision.ExternalApiKey = options.VisionApiKey;
    }
}
```

### 9.4 Update `CmdVisual` Help Text

Replace the existing help text (line 1195-1205):

```csharp
Console.WriteLine("Usage: winformslint visual analyze <form-assembly.dll> [--layer heuristic|vision|both] [--config <path>]");
Console.WriteLine();
Console.WriteLine("Commands:");
Console.WriteLine("  analyze <dll>              Run visual analysis on form screenshot");
Console.WriteLine();
Console.WriteLine("Options:");
Console.WriteLine("  --layer heuristic|vision|both    Which analysis layers to run");
Console.WriteLine("  --config <path>                  Path to .winformslint.json");
Console.WriteLine("  --form <TypeName>                Form type to check");
Console.WriteLine("  --vision-backend onnx|external   Vision backend to use (default: onnx)");
Console.WriteLine("  --vision-endpoint <url>          External API endpoint URL");
Console.WriteLine("  --vision-model <name>            External model name");
Console.WriteLine("  --vision-api-key <key>           External API key (optional)");
```

### 9.5 Update Global Help (`PrintHelp`)

Add to the `visual` line:

```csharp
Console.WriteLine("  visual analyze <dll> [--layer heuristic|vision|both] [--config <path>] [--vision-backend onnx|external] [--vision-endpoint <url>] [--vision-model <name>] [--vision-api-key <key>]");
```

### 9.6 Example Usage

```bash
# Use external backend (LM Studio running locally)
winformslint visual analyze BrokenDemoForm.dll --layer vision --vision-backend external --vision-endpoint http://localhost:1234/v1/chat/completions --vision-model llava-1.5-7b-q4

# Use external backend with API key (Groq)
winformslint visual analyze BrokenDemoForm.dll --layer vision --vision-backend external --vision-endpoint https://api.groq.com/openai/v1/chat/completions --vision-model llama-3.2-11b-vision-instruct --vision-api-key gsk_xxxxx

# Use local ONNX model (default, explicit)
winformslint visual analyze BrokenDemoForm.dll --layer vision --vision-backend onnx

# Use config file + external override
winformslint visual analyze BrokenDemoForm.dll --config .winformslint.json --vision-endpoint http://localhost:8000/v1/chat/completions --vision-model qwen2.5-vl-7b
```

---

## 10. Error Handling Strategy

### 10.1 Exception Hierarchy

Single exception type: `VisionBackendException : Exception`

| Scenario | Exception Message Pattern | Recovery |
|----------|--------------------------|----------|
| Config validation fails | "Vision config validation failed: ..." | Print to stderr, skip vision, continue with layout-only |
| ONNX model file not found | "[Vision model not available]" | Non-throwing; returns sentinel string |
| ONNX inference fails | "[Vision model inference failed]" | Non-throwing; returns sentinel string |
| HTTP request timeout | "Request to {url} timed out after {N} seconds." | Catch in LayoutChecker, log, continue |
| HTTP 4xx/5xx | "External vision API returned status {code}..." | Catch in LayoutChecker, log, continue |
| Response parsing fails | "[Unexpected response format — no content found]" | Non-throwing; returns sentinel string |
| Unknown backend | "Unknown vision backend: 'X'. Use 'onnx' or 'external'." | Throw; caught by LayoutChecker |
| Endpoint not reachable | Backend.IsReady = false; logged | Skip vision, continue with layout-only |

### 10.2 Error Handling in LayoutChecker

All vision errors are **non-fatal**. They log to `Console.Error` and allow the check to proceed with layout-only results:

```csharp
catch (Exception ex)
{
    Console.Error.WriteLine($"  [Vision] Error: {ex.Message}");
    // visualResult may still contain heuristic issues
}
```

### 10.3 Timeout Behavior

- **ONNX backend:** Uses `Task.Run` with no explicit timeout — the ONNX inference runs synchronously in a background thread. Timeout is handled by the outer `WaitForAny` mechanism in `LayoutChecker`.
- **External backend:** `HttpClient.Timeout` is set to `config.TimeoutSeconds`. If exceeded, `TaskCanceledException` is caught and re-thrown as `VisionBackendException`.

---

## 11. Configuration Validation

### 11.1 Validation Rules

| Property | Condition | Error |
|----------|-----------|-------|
| `Backend` | Must be "onnx" or "external" (case-insensitive) | "Unknown vision backend" |
| `ExternalEndpoint` | Required when Backend = "external" | "ExternalEndpoint is required..." |
| `ExternalEndpoint` | Must be a valid absolute URI | "ExternalEndpoint is not a valid URL" |
| `ExternalModel` | Required when Backend = "external" | "ExternalModel is required..." |
| `TimeoutSeconds` | Must be >= 1 | "TimeoutSeconds must be at least 1" |
| `TimeoutSeconds` | Warning if > 300 | "TimeoutSeconds exceeds 300 seconds" |
| `ModelPath` | When Backend = "onnx", if file does not exist and AutoDownload = false | Logged as warning (VisionModelRunner handles download) |

### 11.2 Where Validation Is Called

1. `VisionBackendFactory.Create()` — throws on validation failure
2. CLI: if `--vision-backend external` is used, validate endpoint/model exist at parse time before starting the check
3. `--help` always shows all available flags regardless of config

### 11.3 JSON Config Example

```json
{
  "version": "2.0",
  "rules": {
    "L001": "error",
    "L002": "error"
  },
  "visual": {
    "enabled": true,
    "layer": "both",
    "vision": {
      "backend": "external",
      "external_endpoint": "http://localhost:1234/v1/chat/completions",
      "external_model": "llava-1.5-7b-q4",
      "external_api_key": null,
      "timeout_seconds": 30,
      "questions": [
        "Are there any visually overlapping UI elements?",
        "Is any text cut off or partially hidden?",
        "Are the buttons and inputs visually aligned?"
      ]
    }
  }
}
```

---

## 12. Project File Changes

### 12.1 `WinFormsLayoutInspector.csproj`

No changes needed. `System.Net.Http` is available by default in .NET 8. No new NuGet packages required.

### 12.2 `WinFormsLayoutInspector.Cli.csproj`

No changes needed. All code uses existing references.

---

## 13. Implementation Order

Execute in this order to maximize incremental buildability:

1. **`VisionBackendException.cs`** — no dependencies, can build immediately
2. **`IVisionBackend.cs`** — no dependencies, can build immediately
3. **`OnnxVisionBackend.cs`** — depends on VisionModelRunner additions
4. **Add `CaptionFromBytes`/`QuestionAnswerFromBytes` to `VisionModelRunner.cs`** — enables OnnxVisionBackend
5. **`VisionBackendFactory.cs`** — depends on interface + OnnxVisionBackend
6. **`ExternalVisionBackend.cs`** — no dependencies (HttpClient is built-in)
7. **Update `VisualAnalysisConfig.cs`** — add new properties + Validate()
8. **Update `LayoutChecker.cs`** — wire in the factory (two overloads)
9. **Update `Program.cs` (CLI)** — add flags, parsing, help text
10. **Test end-to-end** — `dotnet build` all three projects

---

## 14. Supported External Endpoints (Reference Table)

| Service | Endpoint | Model Examples | Auth Required |
|---------|----------|---------------|---------------|
| LM Studio | `http://localhost:1234/v1/chat/completions` | `llava-1.5-7b-q4`, `llama-3.2-11b-vision` | No |
| vLLM | `http://localhost:8000/v1/chat/completions` | `llava-1.5-7b`, `Qwen2.5-VL-7B` | No |
| Ollama | `http://localhost:11434/v1/chat/completions` | `llava`, `llama3.2-vision` | No |
| llama.cpp | `http://localhost:8080/v1/chat/completions` | `llava` | No |
| OpenAI | `https://api.openai.com/v1/chat/completions` | `gpt-4o`, `gpt-4o-mini` | Yes |
| Groq | `https://api.groq.com/openai/v1/chat/completions` | `llama-3.2-11b-vision` | Yes |
| Together AI | `https://api.together.xyz/v1/chat/completions` | `llava-1.5-7b-q4` | Yes |
| Azure OpenAI | `https://{resource}.openai.azure.com/openai/deployments/{dep}/chat/completions?api-version=2024-02-01` | `gpt-4o` | Yes (API key) |

---

## 15. Risk Assessment & Gotchas

1. **ONNX inference is synchronous inside `Task.Run`** — the `OnnxVisionBackend` methods wrap them in `Task.Run`, which is fine inside the STA thread since `CheckWithVisualAsync` already runs on a dedicated background STA thread.

2. **Base64 image size** — PNG screenshots of forms can be 200-800KB. Base64 encoding adds ~33%, so 260-1000KB per request. Ensure the external backend accepts this size. Most OpenAI-compatible servers handle up to 20MB.

3. **External backend `HttpClient` lifecycle** — The current design creates a new `HttpClient` per `ExternalVisionBackend` instance. For the CLI (one-off checks), this is fine. If this becomes a long-running service, consider `IHttpClientFactory`.

4. **`VisionModelRunner` singleton sharing** — `OnnxVisionBackend` does NOT own `VisionModelRunner` lifetime (it is a singleton). The `_disposed` flag in `OnnxVisionBackend` only marks the adapter as disposed, not the underlying runner.

5. **JSON property naming** — The new `VisionConfig` properties use PascalCase C# names but `[JsonPropertyName]` attributes map them to snake_case in JSON, matching the existing convention (`external_endpoint`, `external_model`, etc.).

6. **Thread safety** — `VisionBackendFactory.Create()` is called inside the STA thread, so no concurrency concern. `ExternalVisionBackend.IsReady` uses a lock for the lazy-initialization reachability check.

7. **`VisionAnswerParser` compatibility** — Both backends return plain text strings, which `VisionAnswerParser.ParseAnswer()` already handles. No parser changes needed.
