using Microsoft.EntityFrameworkCore;
using Nullref.EFCore.Extensions;

namespace Nullref.Timesheets.DataStorage.Migrations;

/// <summary>
/// The context every migration is generated against and applied with (standards.md §6). It exists
/// only to give this schema its own EF history table, <c>__ef_migration</c>, instead of EF's default
/// <c>__EFMigrationsHistory</c>.
/// </summary>
/// <remarks>
/// EF filters a migrations assembly by the exact <see cref="DbContext"/> type, so the design-time
/// factory, <c>dotnet ef migrations add --context</c> and the runner in <see cref="Program"/> must all
/// use this type. A migration generated against plain <see cref="DataContext"/> would be found by
/// nothing.
/// </remarks>
public class DataMigrationContext : DataContext
{
    public const string HistoryTable = "__ef_migration";

    public DataMigrationContext(IContextStartup startup, DbContextOptions options) : base(startup, options)
    {
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {
        optionsBuilder.UseNpgsql(x => x.MigrationsHistoryTable(HistoryTable));
        base.OnConfiguring(optionsBuilder);
    }
}
