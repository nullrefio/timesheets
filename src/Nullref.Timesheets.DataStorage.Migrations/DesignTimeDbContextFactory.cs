using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Nullref.EFCore.Extensions;

namespace Nullref.Timesheets.DataStorage.Migrations;

/// <summary>
/// Design-time factory used by <c>dotnet ef</c>. Builds a <see cref="DataMigrationContext"/> — never
/// the plain <see cref="DataContext"/>, see that class for why.
/// </summary>
/// <remarks>
/// Generating a migration does not open a connection, so the connection string only matters for
/// <c>dotnet ef database update</c>. It comes from the <c>POSTGRES_CONNECTION_STRING</c>
/// environment variable; the fallback is a local developer database, never a shared one.
/// <code>
/// cd src/Nullref.Timesheets.DataStorage.Migrations
/// dotnet ef migrations add &lt;PascalName&gt; -p . -s . --context DataMigrationContext
/// </code>
/// </remarks>
public class DesignTimeDbContextFactory : IDesignTimeDbContextFactory<DataMigrationContext>
{
    public DataMigrationContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable("POSTGRES_CONNECTION_STRING")
            ?? "Host=localhost;Database=timesheets;Username=postgres;Password=postgres";

        var options = new DbContextOptionsBuilder<DataMigrationContext>()
            .UseTimesheetsNpgsql(connectionString)
            .Options;

        return new DataMigrationContext(new ContextStartup(null), options);
    }
}
