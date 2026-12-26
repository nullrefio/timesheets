using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Utilities;

namespace Nullref.Timesheets.Integrations.Ai.Tests;

public class ClaudeDocumentExtractorTests
{
    private sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return respond(request);
        }
    }

    private sealed class Factory(HttpMessageHandler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }

    private static readonly AiSettings Settings = new() { ApiKey = "key-123", BaseUrl = "https://claude.example.test" };
    private static readonly DocumentExtractionRequest Pdf = new([1, 2, 3], "application/pdf", new LocalDate(2026, 10, 12), new LocalDate(2026, 10, 18));

    private static ClaudeDocumentExtractor Extractor(FakeHandler handler)
        => new(new Factory(handler), Settings, NullLogger<ClaudeDocumentExtractor>.Instance);

    private static HttpResponseMessage Json(HttpStatusCode status, string json)
        => new(status) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };

    [Fact]
    public async Task Extract_SendsTheScanWithAForcedToolAndReturnsTheToolInput()
    {
        // Arrange
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
            """{"content":[{"type":"text","text":"ok"},{"type":"tool_use","name":"record_timesheet","input":{"shifts":[]}}]}"""));

        // Act
        var result = await Extractor(handler).Extract(Pdf, CancellationToken.None);

        // Assert
        Assert.Equal("""{"shifts":[]}""", result);
        Assert.Equal("https://claude.example.test/v1/messages", handler.Request!.RequestUri!.ToString());
        Assert.Equal("key-123", handler.Request.Headers.GetValues("x-api-key").Single());
        Assert.Equal("2023-06-01", handler.Request.Headers.GetValues("anthropic-version").Single());
        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("claude-sonnet-5-5", body.RootElement.GetProperty("model").GetString());
        Assert.Equal("tool", body.RootElement.GetProperty("tool_choice").GetProperty("type").GetString());
        Assert.Equal("record_timesheet", body.RootElement.GetProperty("tool_choice").GetProperty("name").GetString());
        var content = body.RootElement.GetProperty("messages")[0].GetProperty("content");
        Assert.Equal("document", content[0].GetProperty("type").GetString());
        Assert.Equal("AQID", content[0].GetProperty("source").GetProperty("data").GetString());
        Assert.Contains("2026-10-12", content[1].GetProperty("text").GetString());
    }

    [Fact]
    public async Task Extract_SendsAnImageAsAnImageBlock()
    {
        // Arrange
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK,
            """{"content":[{"type":"tool_use","name":"record_timesheet","input":{"shifts":[]}}]}"""));

        // Act
        await Extractor(handler).Extract(Pdf with { ContentType = "image/png" }, CancellationToken.None);

        // Assert
        using var body = JsonDocument.Parse(handler.Body!);
        var block = body.RootElement.GetProperty("messages")[0].GetProperty("content")[0];
        Assert.Equal("image", block.GetProperty("type").GetString());
        Assert.Equal("image/png", block.GetProperty("source").GetProperty("media_type").GetString());
    }

    [Fact]
    public async Task Extract_WhenTheApiRefuses_Throws()
    {
        // Arrange
        var handler = new FakeHandler(_ => Json(HttpStatusCode.TooManyRequests, """{"error":{}}"""));

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => Extractor(handler).Extract(Pdf, CancellationToken.None));
    }

    [Fact]
    public async Task Extract_WhenThereIsNoToolResult_Throws()
    {
        // Arrange
        var handler = new FakeHandler(_ => Json(HttpStatusCode.OK, """{"content":[{"type":"text","text":"I cannot read this"}]}"""));

        // Act & Assert
        await Assert.ThrowsAsync<InvalidOperationException>(() => Extractor(handler).Extract(Pdf, CancellationToken.None));
    }

    [Fact]
    public void ToolSchema_IsValidJson()
    {
        // Act
        using var schema = JsonDocument.Parse(DocumentExtraction.SchemaJson);

        // Assert
        Assert.Equal("object", schema.RootElement.GetProperty("type").GetString());
    }

    [Fact]
    public void AddAiIntegration_WithoutAKey_RegistersNoReader()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddAiIntegration(new AiSettings());

        // Assert
        Assert.DoesNotContain(services, x => x.ServiceType == typeof(IDocumentExtractor));
    }

    [Fact]
    public void AddAiIntegration_WithAKey_RegistersTheReader()
    {
        // Arrange
        var services = new ServiceCollection();

        // Act
        services.AddAiIntegration(Settings);

        // Assert
        Assert.Contains(services, x => x.ServiceType == typeof(IDocumentExtractor));
    }
}
