using Microsoft.Extensions.DependencyInjection;
using Nullref.Timesheets.DataStorage;

namespace Nullref.Timesheets.MockData.Tests;

/// <summary>Generates once per distinct (seed, day) and shares the result: generation drives the whole service graph and takes a few seconds.</summary>
public sealed class GeneratedData : IAsyncLifetime
{
    public static readonly DateTime Now = new(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc);

    public ServiceProvider Provider { get; private set; } = null!;
    public MockDataSummary Summary { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        (Provider, Summary) = await Generate(1);
    }

    public static async Task<(ServiceProvider, MockDataSummary)> Generate(int seed, MockDataScale scale = MockDataScale.Small, int? clinicians = null)
    {
        var name = "mock-" + Guid.NewGuid().ToString("N");
        var provider = MockDataHost.Build(o => o.UseInMemoryDatabase(name).ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning)), Now);
        var summary = await new MockDataGenerator(provider).Generate(new MockDataOptions { Seed = seed, Scale = scale, ClinicianCount = clinicians });
        return (provider, summary);
    }

    public DataContext NewContext() => Provider.CreateScope().ServiceProvider.GetRequiredService<DataContext>();

    public Task DisposeAsync()
    {
        Provider.Dispose();
        return Task.CompletedTask;
    }
}
