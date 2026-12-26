using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetDocument.Services;

namespace Nullref.Timesheets.Integrations.Ai;

public static class AiServiceCollectionExtensions
{
    /// <summary>
    /// Registers the (already bound) <c>Ai</c> settings and, only when a key is configured, the Claude reader. Without the reader scans are stored
    /// unread and the clinician types the hours beside them.
    /// </summary>
    public static IServiceCollection AddAiIntegration(this IServiceCollection services, AiSettings settings)
    {
        services.AddSingleton(settings);
        // TODO(next-phase): configure Ai__ApiKey on every environment that demos this.
        if (!settings.IsConfigured)
            return services;

        services.AddHttpClient(ClaudeDocumentExtractor.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(Math.Clamp(settings.TimeoutSeconds, 5, 85)));
        services.AddScoped<IDocumentExtractor, ClaudeDocumentExtractor>();
        return services;
    }
}
