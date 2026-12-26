using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.Integrations.Hirehub.Services;

namespace Nullref.Timesheets.Integrations.Hirehub;

public static class HirehubServiceCollectionExtensions
{
    /// <summary>Registers the (already bound) <c>Hirehub</c> settings and the named HTTP client. The services carry <c>[ScopedLifetime]</c> and are found by the host's assembly scan.</summary>
    public static IServiceCollection AddHirehubIntegration(this IServiceCollection services, HirehubSettings settings)
    {
        services.AddSingleton(settings);
        services.AddHttpClient(HirehubPlacementClient.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(30));
        return services;
    }
}
