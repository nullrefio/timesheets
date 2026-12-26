using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Senders;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Nullref.Common.Caching;
using Nullref.Common.DependencyInjection;
using Nullref.Common.ModelBases;
using Nullref.EFCore.Extensions;
using Nullref.Timesheets.DataStorage.Services.Core;

namespace Nullref.Timesheets.MockData;

/// <summary>
/// The real service graph (the same attribute-installed services the API runs) over a database the caller chooses.
/// The generator drives it exactly as a client would: sign in as a person, call a service, switch person.
/// </summary>
public static class MockDataHost
{
    /// <param name="configureDatabase">PostgreSQL for a real database, InMemory for a smoke run or a test.</param>
    /// <param name="fixedNowUtc">Pins the clock (tests). Null uses the real clock.</param>
    public static ServiceProvider Build(Action<DbContextOptionsBuilder> configureDatabase, DateTime? fixedNowUtc = null, Action<ILoggingBuilder>? logging = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var services = new ServiceCollection();

        services.AddLogging(b => (logging ?? (x => x.SetMinimumLevel(LogLevel.Warning)))(b));
        services.AddSingleton<IContextStartup>(new ContextStartup(null));
        services.AddDbContext<DataContext>(configureDatabase);
        services.AddSingleton(new JwtSettings { Issuer = "mock", Audience = "mock", SigningKey = "mock-signing-key-mock-signing-key-0123456789" });
        // The links stored in the demo messages point at the site the data is for (the deploy passes it in); a local run keeps localhost.
        var siteUrl = Environment.GetEnvironmentVariable("ApprovalLink__WebsiteBaseUrl");
        services.AddSingleton(new ApprovalLinkSettings
        {
            WebsiteBaseUrl = string.IsNullOrWhiteSpace(siteUrl) ? "http://localhost:5724" : siteUrl,
            ShortLinkBaseUrl = Environment.GetEnvironmentVariable("Notification__ShortLinkBaseUrl") ?? string.Empty,
        });
        services.AddSingleton(new InvoiceSettings());
        services.AddSingleton(new StripeSettings());
        services.AddSingleton(new QuickBooksSettings());
        // Capture mode: every message is stored in the inbox and none is handed to a provider.
        services.AddSingleton(new NotificationSettings());
        services.AddNotificationSenders();
        if (fixedNowUtc is { } now)
            services.AddSingleton<IDateService>(new FixedDateService(now));
        else
            services.AddSingleton<IDateService>(new DateService());
        services.AddSingleton<ICacheProvider, MemoryCacheProvider>();
        services.AddScoped<UserContextModel>();
        services.AddScoped<IUserContextService>(sp => sp.GetRequiredService<UserContextModel>());
        services.InstallServicesAllAssemblies(configuration, typeof(ServiceBase).Assembly.ToAssemblies().Include<ServiceBase>());

        return services.BuildServiceProvider();
    }
}

public sealed class FixedDateService(DateTime now) : IDateService
{
    public DateTime CurrentDate => now;
    public Func<DateTime> Function { get; } = () => now;
    public DateTime Today => now.Date;
}
