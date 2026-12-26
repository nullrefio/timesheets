using Microsoft.Extensions.DependencyInjection;
using System.Text.Json;
using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Services;

/// <summary>Asks the GSA Per Diem API for the rates of one city. Not a CQRS service: only the refresh job calls it.</summary>
public interface IGsaClient
{
    /// <summary>The places GSA names for the city, none when the answer is the standard rate. Throws when GSA cannot be reached or refuses.</summary>
    Task<IReadOnlyList<GsaRates>> Fetch(string city, string state, int fiscalYear, CancellationToken cancellationToken = default);
}

/// <summary>
/// The GSA Per Diem API v2 over plain <see cref="HttpClient"/>: <c>GET {BaseUrl}/rates/city/{city}/state/{ST}/year/{fiscalYear}</c> with the key in the
/// <c>x-api-key</c> header. A city with a period, apostrophe or hyphen is sent with the period removed and the others turned into spaces, as GSA asks.
/// </summary>
public class GsaClient : IGsaClient
{
    public const string HttpClientName = "gsa";

    private readonly GsaSettings _settings;
    private readonly IHttpClientFactory _httpClientFactory;

    public GsaClient(GsaSettings settings, IHttpClientFactory httpClientFactory)
    {
        _settings = settings.ThrowIfArgumentNull();
        _httpClientFactory = httpClientFactory.ThrowIfArgumentNull();
    }

    public async Task<IReadOnlyList<GsaRates>> Fetch(string city, string state, int fiscalYear, CancellationToken cancellationToken = default)
    {
        var path = $"{_settings.BaseUrl.TrimEnd('/')}/rates/city/{Uri.EscapeDataString(GsaRates.Normalise(city))}/state/{Uri.EscapeDataString(state.ToUpperInvariant())}/year/{fiscalYear}";
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("x-api-key", _settings.ApiKey);

        using var response = await _httpClientFactory.CreateClient(HttpClientName).SendAsync(request, cancellationToken);
        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"GSA answered {(int)response.StatusCode} for {city}, {state}.");

        return Parse(json, state.ToUpperInvariant(), fiscalYear);
    }

    /// <summary>Reads the v2 answer: <c>rates[].rate[]</c> with <c>months.month[]</c> (<c>number</c>, <c>value</c>), <c>meals</c>, <c>county</c>, <c>city</c> and <c>standardRate</c>.</summary>
    public static IReadOnlyList<GsaRates> Parse(string json, string state, int fiscalYear)
    {
        using var document = JsonDocument.Parse(json);
        var result = new List<GsaRates>();
        if (!document.RootElement.TryGetProperty("rates", out var rates) || rates.ValueKind != JsonValueKind.Array)
            return result;

        foreach (var group in rates.EnumerateArray())
        {
            if (!group.TryGetProperty("rate", out var entries) || entries.ValueKind != JsonValueKind.Array)
                continue;

            foreach (var entry in entries.EnumerateArray())
            {
                var standard = entry.TryGetProperty("standardRate", out var s) && string.Equals(s.GetString(), "true", StringComparison.OrdinalIgnoreCase);
                var city = entry.TryGetProperty("city", out var c) ? c.GetString() : null;
                if (standard || string.IsNullOrWhiteSpace(city) || !entry.TryGetProperty("months", out var months) || !months.TryGetProperty("month", out var list))
                    continue;

                var lodging = new decimal[12];
                var seen = 0;
                foreach (var month in list.EnumerateArray())
                {
                    var number = month.GetProperty("number").GetInt32();
                    if (number is < 1 or > 12)
                        continue;
                    lodging[number - 1] = month.GetProperty("value").GetDecimal();
                    seen++;
                }

                if (seen != 12 || !entry.TryGetProperty("meals", out var meals))
                    continue;

                result.Add(new GsaRates(fiscalYear, state, city.Trim(), entry.TryGetProperty("county", out var county) ? county.GetString() : null, meals.GetDecimal(), lodging));
            }
        }

        return result;
    }
}

public static class GsaRegistration
{
    /// <summary>Registers the (already bound) <c>Gsa</c> settings, the named HTTP client and the client. Without a key the refresh job does nothing.</summary>
    public static IServiceCollection AddGsaIntegration(this IServiceCollection services, GsaSettings settings)
    {
        services.AddSingleton(settings);
        services.AddHttpClient(GsaClient.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(20));
        services.AddScoped<IGsaClient, GsaClient>();
        return services;
    }
}
