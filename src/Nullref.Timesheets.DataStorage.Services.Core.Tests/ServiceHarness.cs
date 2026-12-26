using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Senders;
using Microsoft.Extensions.Configuration;
using Nullref.Common.Caching;
using Nullref.Common.DependencyInjection;
using Nullref.Common.ModelBases;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>
/// The real service graph over a fresh in-memory database, with a pinned clock and a settable caller.
/// Tests seed entities straight into <see cref="Context"/> and call the services as a given account.
/// </summary>
public sealed class ServiceHarness : IDisposable
{
    /// <summary>"Today" for every test: Wednesday 2026-10-14, 12:00 UTC.</summary>
    public static readonly DateTime Now = new(2026, 10, 14, 12, 0, 0, DateTimeKind.Utc);

    private readonly ServiceProvider _root;
    private readonly IServiceScope _scope;

    public ServiceHarness(Action<IServiceCollection>? configure = null)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection().Build();
        var services = new ServiceCollection();
        var databaseName = "ts-" + Guid.NewGuid().ToString("N");

        services.AddLogging();
        services.AddSingleton<Nullref.EFCore.Extensions.IContextStartup>(new Nullref.EFCore.Extensions.ContextStartup(null));
        services.AddDbContext<DataContext>(o => o.UseInMemoryDatabase(databaseName).ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)));
        services.AddSingleton(new JwtSettings { Issuer = "i", Audience = "a", SigningKey = "test-signing-key-test-signing-key-0123456789" });
        services.AddSingleton(new ApprovalLinkSettings { WebsiteBaseUrl = "https://example.test" });
        services.AddSingleton(new InvoiceSettings());
        services.AddSingleton(new StripeSettings());
        services.AddSingleton(new QuickBooksSettings());
        services.AddSingleton(new NotificationSettings());
        services.AddNotificationSenders();
        services.AddSingleton<IDateService>(new FixedDateService(Now));
        services.AddSingleton<ICacheProvider, MemoryCacheProvider>();
        services.AddScoped<UserContextModel>();
        services.AddScoped<IUserContextService>(sp => sp.GetRequiredService<UserContextModel>());
        services.InstallServicesAllAssemblies(configuration, typeof(ServiceBase).Assembly.ToAssemblies().Include<ServiceBase>());

        configure?.Invoke(services);

        _root = services.BuildServiceProvider();
        _scope = _root.CreateScope();
    }

    public DataContext Context => Get<DataContext>();

    public T Get<T>() where T : notnull => _scope.ServiceProvider.GetRequiredService<T>();

    /// <summary>Makes <paramref name="user"/> the caller of every service from now on.</summary>
    public void SignInAs(AppUser user) => Get<UserContextModel>().UserId = user.Id;

    public void SignOut() => Get<UserContextModel>().UserId = Guid.Empty;

    public void Dispose()
    {
        _scope.Dispose();
        _root.Dispose();
    }
}

public sealed class FixedDateService(DateTime now) : IDateService
{
    public DateTime CurrentDate => now;
    public Func<DateTime> Function { get; } = () => now;
    public DateTime Today => now.Date;
}
