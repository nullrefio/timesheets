using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Utilities;

namespace Nullref.Timesheets.Integrations.Ai;

/// <summary>
/// Reads a paper timesheet with the Claude Messages API. The scan goes in as an image or PDF block; the model is forced to call one tool whose input
/// schema is <see cref="DocumentExtraction.SchemaJson"/>, and that tool input is the answer. The caller validates it; nothing here is trusted either.
/// </summary>
public sealed class ClaudeDocumentExtractor : IDocumentExtractor
{
    public const string HttpClientName = "claude-documents";
    public const string AnthropicVersion = "2023-06-01";

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly AiSettings _settings;
    private readonly ILogger<ClaudeDocumentExtractor> _logger;

    public ClaudeDocumentExtractor(IHttpClientFactory httpClientFactory, AiSettings settings, ILogger<ClaudeDocumentExtractor> logger)
    {
        _httpClientFactory = httpClientFactory;
        _settings = settings;
        _logger = logger;
    }

    public async Task<string> Extract(DocumentExtractionRequest request, CancellationToken cancellationToken)
    {
        var body = BuildRequest(request);

        using var message = new HttpRequestMessage(HttpMethod.Post, new Uri(new Uri(_settings.BaseUrl.TrimEnd('/') + "/"), "v1/messages"))
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        message.Headers.Add("x-api-key", _settings.ApiKey);
        message.Headers.Add("anthropic-version", AnthropicVersion);

        using var response = await _httpClientFactory.CreateClient(HttpClientName).SendAsync(message, cancellationToken);
        var text = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            _logger.LogWarning("The reader answered {Status}", (int)response.StatusCode);
            throw new InvalidOperationException($"The reader answered {(int)response.StatusCode}.");
        }

        return ToolInput(text);
    }

    internal JsonObject BuildRequest(DocumentExtractionRequest request)
    {
        var data = Convert.ToBase64String(request.Content);
        JsonObject scan = request.ContentType == "application/pdf"
            ? new JsonObject { ["type"] = "document", ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = "application/pdf", ["data"] = data } }
            : new JsonObject { ["type"] = "image", ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = request.ContentType, ["data"] = data } };

        var prompt = $"This is a facility's paper timesheet for one clinician. Read every worked shift on it and record them with the {DocumentExtraction.ToolName} tool. "
            + $"The week runs {request.WeekStart:yyyy-MM-dd} to {request.WeekEnd:yyyy-MM-dd}; use that to read the year and to place dates that show only a day or month. "
            + "Use 24-hour times. Do not guess: when a value is unclear, give your best reading, lower the row's confidence and list the field in uncertainFields. "
            + "Leave out rows with no hours. Record the name written as the facility signer, if any.";

        return new JsonObject
        {
            ["model"] = _settings.Model,
            ["max_tokens"] = 4096,
            ["tools"] = new JsonArray(new JsonObject
            {
                ["name"] = DocumentExtraction.ToolName,
                ["description"] = "Record the shifts read from the paper timesheet.",
                ["input_schema"] = JsonNode.Parse(DocumentExtraction.SchemaJson),
            }),
            ["tool_choice"] = new JsonObject { ["type"] = "tool", ["name"] = DocumentExtraction.ToolName },
            ["messages"] = new JsonArray(new JsonObject
            {
                ["role"] = "user",
                ["content"] = new JsonArray(scan, new JsonObject { ["type"] = "text", ["text"] = prompt }),
            }),
        };
    }

    /// <summary>The input of the tool call in a Messages API response, as JSON text.</summary>
    internal static string ToolInput(string responseJson)
    {
        using var document = JsonDocument.Parse(responseJson);
        if (document.RootElement.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
        {
            foreach (var block in content.EnumerateArray())
            {
                if (block.TryGetProperty("type", out var type) && type.GetString() == "tool_use"
                    && block.TryGetProperty("name", out var name) && name.GetString() == DocumentExtraction.ToolName
                    && block.TryGetProperty("input", out var input))
                    return input.GetRawText();
            }
        }

        throw new InvalidOperationException("The reader's answer has no tool result.");
    }
}
