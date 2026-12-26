using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Utilities;

namespace Nullref.Timesheets.Integrations.Geolocation;

public static class GeolocationServiceCollectionExtensions
{
    /// <summary>
    /// Registers the (already bound) <c>Geolocation</c> settings and, only when they are configured, the ZIP lookup. Without the lookup,
    /// <see cref="IFacilityGeocoder"/> does nothing and facility coordinates are typed in.
    /// </summary>
    public static IServiceCollection AddGeolocationIntegration(this IServiceCollection services, GeolocationSettings settings)
    {
        services.AddSingleton(settings);
        if (!settings.IsConfigured)
            return services;

        services.AddHttpClient(ZipCoordinateLookup.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(10));
        services.AddScoped<IZipCoordinateLookup, ZipCoordinateLookup>();
        return services;
    }
}
