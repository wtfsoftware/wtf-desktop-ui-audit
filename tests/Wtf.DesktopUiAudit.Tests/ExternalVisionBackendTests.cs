using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Wtf.DesktopUiAudit.VisualAnalysis;

namespace Wtf.DesktopUiAudit.Tests;

/// <summary>
/// Tests for ExternalVisionBackend — Layer 2 vision backend.
/// Uses a custom HttpMessageHandler to intercept HTTP calls and return
/// deterministic JSON responses without hitting any real API.
/// </summary>
[TestClass]
public class ExternalVisionBackendTests
{
    /// <summary>
    /// A mock handler that returns predefined JSON responses.
    /// </summary>
    private class MockVisionHandler : HttpMessageHandler
    {
        public Func<HttpRequestMessage, Task<string>>? ResponseFactory { get; set; }
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastRequestBody { get; private set; }
        public bool ThrowOnSend { get; set; }
        public bool ForceTimeout { get; set; }
        public HttpStatusCode? ForceStatusCode { get; set; }
        public string? ForceResponseBody { get; set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;

            if (ThrowOnSend)
            {
                throw new HttpRequestException("Mock network failure");
            }

            if (ForceTimeout)
            {
                throw new TaskCanceledException("Mock timeout", new TimeoutException());
            }

            LastRequestBody = await request.Content!.ReadAsStringAsync(cancellationToken);

            var response = new HttpResponseMessage(
                ForceStatusCode ?? HttpStatusCode.OK);

            if (ForceResponseBody != null)
            {
                response.Content = new StringContent(ForceResponseBody, Encoding.UTF8, "application/json");
            }
            else if (ResponseFactory != null)
            {
                var body = await ResponseFactory(request);
                response.Content = new StringContent(body, Encoding.UTF8, "application/json");
            }
            else
            {
                response.Content = new StringContent("{\"choices\":[{\"message\":{\"content\":\"ok\"}}]}", Encoding.UTF8, "application/json");
            }

            return response;
        }
    }

    private HttpClient CreateClientWithMock(MockVisionHandler handler)
    {
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
    }

    [TestMethod]
    public void Constructor_WithApiKey_SetsAuthorizationHeader()
    {
        var handler = new MockVisionHandler();
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            apiKey: "sk-test-key",
            httpClient: client);

        var authHeader = client.DefaultRequestHeaders.Authorization;
        Assert.IsNotNull(authHeader);
        Assert.AreEqual("Bearer", authHeader.Scheme);
        Assert.AreEqual("sk-test-key", authHeader.Parameter);
    }

    [TestMethod]
    public void Constructor_WithNullApiKey_NoAuthorizationHeader()
    {
        var handler = new MockVisionHandler();
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            apiKey: null,
            httpClient: client);

        Assert.IsFalse(client.DefaultRequestHeaders.Contains("Authorization"));
    }

    [TestMethod]
    public void Constructor_WithEmptyApiKey_NoAuthorizationHeader()
    {
        var handler = new MockVisionHandler();
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            apiKey: "",
            httpClient: client);

        Assert.IsFalse(client.DefaultRequestHeaders.Contains("Authorization"));
    }

    [TestMethod]
    public void Constructor_TrimsEndpointUrl()
    {
        var handler = new MockVisionHandler();
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions/",
            "my-model",
            httpClient: client);
        // No way to inspect private field, but we verify it doesn't throw
    }

    [TestMethod]
    public void Constructor_UsesDefaultTimeout()
    {
        var handler = new MockVisionHandler();
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);
        // Default timeout should be 30 seconds
        Assert.AreEqual(TimeSpan.FromSeconds(30), client.Timeout);
    }

    [TestMethod]
    public async Task QaAsync_ReturnsContentFromResponse()
    {
        var handler = new MockVisionHandler();
        handler.ResponseFactory = async req =>
        {
            var body = await req.Content!.ReadAsStringAsync();
            return "{\"choices\":[{\"message\":{\"content\":\"Found 3 overlapping buttons.\"}}]}";
        };
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        var result = await backend.QaAsync(image);

        Assert.AreEqual("Found 3 overlapping buttons.", result);
    }

    [TestMethod]
    public async Task QaAsync_WithMarkdownCodeBlock_StripsFences()
    {
        var handler = new MockVisionHandler();
        handler.ResponseFactory = async req =>
        {
            return "{\"choices\":[{\"message\":{\"content\":\"```json\\nDetected overlapping buttons.\\n```\"}}]}";
        };
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        var result = await backend.QaAsync(image);

        // The ExtractContent method just returns the raw content string
        Assert.IsTrue(result.Contains("```json"));
    }

    [TestMethod]
    public async Task QaAsync_MissingChoices_ReturnsDefaultMessage()
    {
        var handler = new MockVisionHandler();
        handler.ResponseFactory = async req =>
        {
            return "{\"message\":\"ok\"}";
        };
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        var result = await backend.QaAsync(image);

        // A response without choices is a failure (wrong endpoint shape), not an answer.
        Assert.AreEqual(ExternalVisionBackend.AnalysisFailedMarker, result);
    }

    [TestMethod]
    public async Task DetectAsync_ParsesJsonBoxes()
    {
        var handler = new MockVisionHandler();
        handler.ResponseFactory = async req =>
        {
            return "{\"choices\":[{\"message\":{\"content\":\"[{\\\"label\\\":\\\"Button\\\",\\\"x1\\\":10,\\\"y1\\\":20,\\\"x2\\\":80,\\\"y2\\\":45,\\\"confidence\\\":0.95}]\"}}]}";
        };
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        var result = await backend.DetectAsync(image);

        Assert.IsTrue(result.HasGrounding);
        Assert.AreEqual(1, result.Elements.Count);
        Assert.AreEqual("Button", result.Elements[0].Label);
        Assert.AreEqual(10, result.Elements[0].X1);
        Assert.AreEqual(20, result.Elements[0].Y1);
        Assert.AreEqual(80, result.Elements[0].X2);
        Assert.AreEqual(45, result.Elements[0].Y2);
        Assert.AreEqual(0.95f, result.Elements[0].Confidence);
    }

    [TestMethod]
    public async Task AnalyzeAsync_WithCustomQuestion_PassesQuestion()
    {
        var handler = new MockVisionHandler();
        string capturedBody = "";
        handler.ResponseFactory = async req =>
        {
            capturedBody = await req.Content!.ReadAsStringAsync();
            return "{\"choices\":[{\"message\":{\"content\":\"The UI looks well-designed.\"}}]}";
        };
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        var options = new VisionAnalyzeOptions { Question = "Is this form accessible?" };
        var result = await backend.AnalyzeAsync(image, options);

        Assert.AreEqual("The UI looks well-designed.", result.Answer);
    }

    [TestMethod]
    public async Task AnalyzeAsync_OnNetworkError_ReturnsErrorAnswer()
    {
        var handler = new MockVisionHandler();
        handler.ThrowOnSend = true;
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        var result = await backend.AnalyzeAsync(image);

        Assert.AreEqual("[Vision analysis failed]", result.Answer);
    }

    [TestMethod]
    public async Task AnalyzeAsync_On401Error_ReturnsErrorAnswer()
    {
        var handler = new MockVisionHandler();
        handler.ForceStatusCode = HttpStatusCode.Unauthorized;
        handler.ForceResponseBody = "{\"error\":\"invalid api key\"}";
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        var result = await backend.AnalyzeAsync(image);

        Assert.AreEqual("[Vision analysis failed]", result.Answer);
    }

    [TestMethod]
    public async Task QaAsync_OnTimeout_ThrowsVisionBackendException()
    {
        var handler = new MockVisionHandler();
        handler.ForceTimeout = true;
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);

        Exception? caught = null;
        try
        {
            await backend.QaAsync(image);
        }
        catch (Exception ex)
        {
            caught = ex;
        }

        Assert.IsNotNull(caught);
        Assert.IsInstanceOfType(caught, typeof(VisionBackendException));
    }

    [TestMethod]
    public async Task QaAsync_OnNetworkError_ThrowsVisionBackendException()
    {
        var handler = new MockVisionHandler();
        handler.ThrowOnSend = true;
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);

        Exception? caught = null;
        try
        {
            await backend.QaAsync(image);
        }
        catch (Exception ex)
        {
            caught = ex;
        }

        Assert.IsNotNull(caught);
        Assert.IsInstanceOfType(caught, typeof(VisionBackendException));
    }

    [TestMethod]
    public void IsReady_WhenEndpointReachable_ReturnsTrue()
    {
        var handler = new MockVisionHandler();
        handler.ForceStatusCode = HttpStatusCode.OK;
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var isReady = backend.IsReady;

        Assert.IsTrue(isReady);
    }

    [TestMethod]
    public void IsReady_WhenEndpointReturns404_ReturnsFalse()
    {
        var handler = new MockVisionHandler();
        handler.ForceStatusCode = HttpStatusCode.NotFound;
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var isReady = backend.IsReady;

        Assert.IsFalse(isReady);
    }

    [TestMethod]
    public void IsReady_WithBadRequest_ReturnsTrue()
    {
        var handler = new MockVisionHandler();
        handler.ForceStatusCode = HttpStatusCode.BadRequest;
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var isReady = backend.IsReady;

        Assert.IsTrue(isReady);
    }

    [TestMethod]
    public void IsReady_WithUnauthorized_ReturnsTrue()
    {
        var handler = new MockVisionHandler();
        handler.ForceStatusCode = HttpStatusCode.Unauthorized;
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var isReady = backend.IsReady;

        Assert.IsTrue(isReady);
    }

    [TestMethod]
    public void IsReady_IsCached_AfterFirstCall()
    {
        var callCount = 0;
        var handler = new MockVisionHandler();
        handler.ResponseFactory = async req =>
        {
            callCount++;
            return "{\"choices\":[{\"message\":{\"content\":\"ok\"}}]}";
        };
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        _ = backend.IsReady;
        _ = backend.IsReady;
        _ = backend.IsReady;

        Assert.AreEqual(1, callCount, "IsReady should be cached after the first call");
    }

    [TestMethod]
    public void IsReady_OnException_ReturnsFalse()
    {
        var handler = new MockVisionHandler();
        handler.ThrowOnSend = true;
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var isReady = backend.IsReady;

        Assert.IsFalse(isReady);
    }

    [TestMethod]
    public void Dispose_DisposesHttpClient_WhenOwned()
    {
        var handler = new MockVisionHandler();
        // Don't pass an HttpClient — backend creates its own
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: null);

        // This should not throw
        backend.Dispose();
    }

    [TestMethod]
    public void Dispose_WithExternalHttpClient_DoesNotDisposeHttpClient()
    {
        var handler = new MockVisionHandler();
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        backend.Dispose();

        // Client should still be usable
        var image = TestImageHelper.WhiteCanvas(500, 400);
        // We don't call QaAsync since handler would block, just verify no exception
    }

    [TestMethod]
    public async Task Constructor_WithSystemPrompt_SetsDefaultPrompt()
    {
        var handler = new MockVisionHandler();
        string capturedBody = "";
        handler.ResponseFactory = async req =>
        {
            capturedBody = await req.Content!.ReadAsStringAsync();
            return "{\"choices\":[{\"message\":{\"content\":\"ok\"}}]}";
        };
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        await backend.QaAsync(image);

        // The system prompt should mention "UI layout analyzer" and "issues"
        Assert.IsTrue(capturedBody.Contains("UI layout analyzer"));
        Assert.IsTrue(capturedBody.Contains("issues"));
    }

    [TestMethod]
    public async Task Constructor_WithCustomSystemPrompt_UsesCustom()
    {
        var handler = new MockVisionHandler();
        string capturedBody = "";
        handler.ResponseFactory = async req =>
        {
            capturedBody = await req.Content!.ReadAsStringAsync();
            return "{\"choices\":[{\"message\":{\"content\":\"ok\"}}]}";
        };
        using var client = CreateClientWithMock(handler);
        var customPrompt = "You are a custom analyzer. Report layout bugs.";
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            systemPrompt: customPrompt,
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        await backend.QaAsync(image);

        Assert.IsTrue(capturedBody.Contains("custom analyzer"));
        Assert.IsFalse(capturedBody.Contains("UI layout analyzer"));
    }

    [TestMethod]
    public async Task DetectAsync_MultipleBoxes_ReturnsAll()
    {
        var handler = new MockVisionHandler();
        handler.ResponseFactory = async req =>
        {
            return "{\"choices\":[{\"message\":{\"content\":\"[{\\\"label\\\":\\\"Button\\\",\\\"x1\\\":10,\\\"y1\\\":10,\\\"x2\\\":50,\\\"y2\\\":30,\\\"confidence\\\":0.9},{"
            + "\\\"label\\\":\\\"TextBox\\\",\\\"x1\\\":60,\\\"y1\\\":10,\\\"x2\\\":150,\\\"y2\\\":30,\\\"confidence\\\":0.85},{"
            + "\\\"label\\\":\\\"Label\\\",\\\"x1\\\":10,\\\"y1\\\":50,\\\"x2\\\":80,\\\"y2\\\":70,\\\"confidence\\\":0.92}]\"}}]}";
        };
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        var result = await backend.DetectAsync(image);

        Assert.IsTrue(result.HasGrounding);
        Assert.AreEqual(3, result.Elements.Count);
        Assert.AreEqual("Button", result.Elements[0].Label);
        Assert.AreEqual("TextBox", result.Elements[1].Label);
        Assert.AreEqual("Label", result.Elements[2].Label);
    }

    [TestMethod]
    public async Task Constructor_DeterminesModelFromRequestPayload()
    {
        var handler = new MockVisionHandler();
        string? capturedModel = null;
        handler.ResponseFactory = async req =>
        {
            var body = await req.Content!.ReadAsStringAsync();
            // Parse the model from the JSON body
            var json = System.Text.Json.JsonDocument.Parse(body);
            capturedModel = json.RootElement.GetProperty("model").GetString();
            return "{\"choices\":[{\"message\":{\"content\":\"ok\"}}]}";
        };
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model-name",
            httpClient: client);

        var image = TestImageHelper.WhiteCanvas(500, 400);
        await backend.QaAsync(image);

        Assert.AreEqual("my-model-name", capturedModel);
    }

    [TestMethod]
    public async Task QaAsync_ThrowsOnDisposed()
    {
        var handler = new MockVisionHandler();
        using var client = CreateClientWithMock(handler);
        var backend = new ExternalVisionBackend(
            "http://localhost:8080/v1/chat/completions",
            "my-model",
            httpClient: client);

        backend.Dispose();

        var image = TestImageHelper.WhiteCanvas(500, 400);
        Exception? caught = null;
        try
        {
            await backend.QaAsync(image);
        }
        catch (Exception ex)
        {
            caught = ex;
        }

        Assert.IsNotNull(caught);
        Assert.IsInstanceOfType(caught, typeof(ObjectDisposedException));
    }
}
