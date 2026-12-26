using System.Net.Http.Headers;
using Microsoft.Extensions.Logging;
using Nullref.Geolocation.ApiGateway.ApiClient;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Utilities;

namespace Nullref.Timesheets.Integrations.Geolocation;

/// <summary>
/// The centre of a US ZIP code from the geolocation API. Registered by <see cref="GeolocationServiceCollectionExtensions"/> only when the
/// integration is configured. A ZIP is a coarse place (the geofence then draws a circle around its centre), so an administrator who wants a
/// tight fence types the facility's own coordinates instead; those always win.
/// </summary>
public class ZipCoordinateLookup : IZipCoordinateLookup
{
    public const string HttpClientName = "GeolocationApi";

    private readonly Func<ILocationClient> _clientFactory;
    private readonly ILogger<ZipCoordinateLookup> _logger;

    public ZipCoordinateLookup(IHttpClientFactory httpClientFactory, GeolocationSettings settings, ILogger<ZipCoordinateLookup> logger)
        : this(() => CreateClient(httpClientFactory, settings), logger)
    {
    }

    internal ZipCoordinateLookup(Func<ILocationClient> clientFactory, ILogger<ZipCoordinateLookup> logger)
    {
        _clientFactory = clientFactory;
        _logger = logger;
    }

    public async Task<GeocodedPoint?> Find(string zipCode)
    {
        try
        {
            var info = await _clientFactory().ZipAsync(zipCode);
            if (info is null || (info.Latitude == 0 && info.Longitude == 0))
                return null;

            return new GeocodedPoint(info.Latitude, info.Longitude);
        }
        catch (Exception exception) when (exception is ApiException or HttpRequestException or TaskCanceledException)
        {
            // The facility is saved without coordinates; the punch is then recorded against "no geofence".
            _logger.LogWarning(exception, "The geolocation lookup for ZIP {Zip} failed.", zipCode);
            return null;
        }
    }

    private static ILocationClient CreateClient(IHttpClientFactory httpClientFactory, GeolocationSettings settings)
    {
        var client = new LocationClient(settings.BaseUrl.TrimEnd('/'), httpClientFactory.CreateClient(HttpClientName));
        if (!string.IsNullOrWhiteSpace(settings.ApiToken))
            client.TemplateAuthorization = new AuthenticationHeaderValue("Bearer", settings.ApiToken.Trim());

        return client;
    }
}
