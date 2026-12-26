using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Nullref.Timesheets.DataStorage;

namespace Nullref.Timesheets.MockData.TestHarness;

/// <summary>
/// Fills a database with mock data and prints what it made.
/// <code>
/// dotnet run --project Nullref.Timesheets.MockData.TestHarness -- --connection "Host=localhost;Database=timesheets;Username=postgres;Password=postgres"
/// dotnet run --project Nullref.Timesheets.MockData.TestHarness -- --in-memory          # smoke run, nothing is kept
/// </code>
/// The connection string can also come from ConnectionStrings__Default, or from appsettings.development.json (local
/// database "timesheets"). The database must already be migrated
/// (<c>dotnet run --project Nullref.Timesheets.DataStorage.Migrations</c>). Every run first CLEARS all data, then generates fresh mock data.
/// </summary>
public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        var inMemory = args.Contains("--in-memory");
        var connection = Option(args, "--connection")
            ?? Environment.GetEnvironmentVariable("ConnectionStrings__Default")
            ?? LocalConnection();
        var seed = int.TryParse(Option(args, "--seed"), out var s) ? s : new MockDataOptions().Seed;
        var clinicians = int.TryParse(Option(args, "--clinicians"), out var c) ? c : (int?)null;
        var scale = string.Equals(Option(args, "--scale"), "small", StringComparison.OrdinalIgnoreCase) ? MockDataScale.Small : MockDataScale.Demo;

        if (args.Contains("--help") || (!inMemory && string.IsNullOrWhiteSpace(connection)))
        {
            Console.WriteLine("Usage: --connection <npgsql connection string> | --in-memory   [--seed <n>] [--scale demo|small] [--clinicians <n>]");
            Console.WriteLine("       (or set ConnectionStrings__Default). The database must be migrated; all existing data is cleared first.");
            return args.Contains("--help") ? 0 : 2;
        }

        var name = "harness-" + Guid.NewGuid().ToString("N");
        using var provider = MockDataHost.Build(inMemory
            ? o => o.UseInMemoryDatabase(name).ConfigureWarnings(w => w.Ignore(Microsoft.EntityFrameworkCore.Diagnostics.InMemoryEventId.TransactionIgnoredWarning))
            : o => o.UseTimesheetsNpgsql(connection!));

        var clock = Stopwatch.StartNew();
        try
        {
            var summary = await new MockDataGenerator(provider).Generate(new MockDataOptions { Seed = seed, Scale = scale, ClinicianCount = clinicians, Progress = line => Console.WriteLine($"[{clock.Elapsed.TotalSeconds:N0}s] {line}") });
            Console.WriteLine(summary);
            Console.WriteLine($"Done in {clock.Elapsed.TotalSeconds:N1}s ({(inMemory ? "in-memory, discarded" : "saved")}).");
            return 0;
        }
        catch (InvalidOperationException ex) when (ex.Message.StartsWith("The database already has data", StringComparison.Ordinal))
        {
            Console.Error.WriteLine(ex.Message);
            return 3;
        }
    }

    /// <summary>The local development database from appsettings.development.json beside the executable, if present.</summary>
    private static string? LocalConnection() =>
        new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.development.json", optional: true)
            .Build()
            .GetConnectionString("Default");

    private static string? Option(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
