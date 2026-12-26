using System.Net.Http.Headers;
using System.Text.Json;
using Nullref.Timesheets.Integrations.Hirehub.Models;

namespace Nullref.Timesheets.Integrations.Hirehub.Services;

public interface IHirehubPlacementClient
{
    /// <summary>One page of placements changed at or after <paramref name="updatedSince"/>, oldest change first.</summary>
    Task<HirehubFeed> GetChanges(DateTimeOffset updatedSince, int page, CancellationToken cancellationToken = default);
}

/// <summary>
/// Reads HireHub's placement change feed. The generated Integration API client in the feed pinned for the other platform has no assignments call, so this
/// reads the one documented endpoint directly with a bearer token; if a client package that has it is adopted, replace this class and keep the interface.
/// </summary>
[ScopedLifetime]
public class HirehubPlacementClient : IHirehubPlacementClient
{
    public const string HttpClientName = "HireHubIntegration";
    public const int PageSize = 100;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly HirehubSettings _settings;

    public HirehubPlacementClient(IHttpClientFactory httpClientFactory, HirehubSettings settings)
    {
        _httpClientFactory = httpClientFactory;
        _settings = settings;
    }

    public async Task<HirehubFeed> GetChanges(DateTimeOffset updatedSince, int page, CancellationToken cancellationToken = default)
    {
        var baseUrl = new Uri(_settings.BaseUrl.TrimEnd('/') + "/");
        var since = Uri.EscapeDataString(updatedSince.UtcDateTime.ToString("o", System.Globalization.CultureInfo.InvariantCulture));
        var url = new Uri(baseUrl, $"api/v1/assignments?updatedSince={since}&page={page}&pageSize={PageSize}");

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _settings.ApiToken.Trim());
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        var client = _httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        return await JsonSerializer.DeserializeAsync<HirehubFeed>(stream, Json, cancellationToken)
            ?? throw new InvalidOperationException("HireHub returned an empty body for the placement feed.");
    }
}
