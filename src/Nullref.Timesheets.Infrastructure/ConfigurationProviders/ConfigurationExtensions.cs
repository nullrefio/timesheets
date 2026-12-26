using Microsoft.Extensions.Configuration;

namespace Nullref.Timesheets.Infrastructure.ConfigurationProviders;

/// <summary>
/// The one configuration source order every runnable in this solution uses (standards.md §20).
/// </summary>
public static class ConfigurationExtensions
{
    /// <summary>
    /// Loads settings in the standard, overridable order — last source wins:
    /// <c>appsettings.json</c>, then <c>appsettings.development.json</c> (Debug builds only; it is
    /// gitignored and per-developer), then command-line arguments, then environment variables
    /// (<c>ConnectionStrings__Default</c>, <c>Jwt__SigningKey</c> …), which is how a deployment sets
    /// every secret.
    /// </summary>
    /// <remarks>
    /// Files are read from <see cref="AppContext.BaseDirectory"/> rather than the working
    /// directory, so a console runnable finds its own appsettings however it is launched.
    /// </remarks>
    public static IConfigurationBuilder StandardConfig(this IConfigurationBuilder builder, string[] args)
    {
        builder.Sources.Clear();

        builder
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false, reloadOnChange: false);
#if DEBUG
        builder.AddJsonFile("appsettings.development.json", optional: true, reloadOnChange: true);
#endif
        return builder
            .AddCommandLine(args)
            .AddEnvironmentVariables();
    }
}
