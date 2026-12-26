using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Logging;

namespace Nullref.Timesheets.DataStorage;

/// <summary>
/// The single place Npgsql is wired up for <see cref="DataContext"/> (standards.md §5), so the API
/// host, the migration runner, the design-time factory and the seeding harness all configure the
/// context identically.
/// </summary>
public static class DataContextExtensions
{
    /// <summary>The assembly that owns the EF migrations.</summary>
    public const string MigrationsAssembly = "Nullref.Timesheets.DataStorage.Migrations";

    /// <summary>
    /// Points the context at PostgreSQL with the migrations assembly set. Snake-case naming and
    /// lazy-loading-off are applied by <see cref="DataContext"/> itself.
    /// </summary>
    public static DbContextOptionsBuilder<T> UseTimesheetsNpgsql<T>(this DbContextOptionsBuilder<T> builder, string connectionString)
        where T : DbContext
    {
        ((DbContextOptionsBuilder)builder).UseTimesheetsNpgsql(connectionString);
        return builder;
    }

    /// <inheritdoc cref="UseTimesheetsNpgsql{T}(DbContextOptionsBuilder{T}, string)"/>
    public static DbContextOptionsBuilder UseTimesheetsNpgsql(this DbContextOptionsBuilder builder, string connectionString)
        => builder
            .UseNpgsql(connectionString, x => x.MigrationsAssembly(MigrationsAssembly))
            .AddInterceptors(new SlowQueryInterceptor());
}

/// <summary>
/// Logs any command that takes longer than <see cref="Threshold"/> (standards.md §5) through
/// EF Core's own logger, at Warning, so a slow query shows up in the normal Serilog stream.
/// </summary>
internal sealed class SlowQueryInterceptor : DbCommandInterceptor
{
    public static readonly TimeSpan Threshold = TimeSpan.FromSeconds(1);

    public override DbDataReader ReaderExecuted(DbCommand command, CommandExecutedEventData eventData, DbDataReader result)
    {
        Check(command, eventData);
        return base.ReaderExecuted(command, eventData, result);
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData, DbDataReader result, CancellationToken cancellationToken = default)
    {
        Check(command, eventData);
        return base.ReaderExecutedAsync(command, eventData, result, cancellationToken);
    }

    private static void Check(DbCommand command, CommandExecutedEventData eventData)
    {
        if (eventData.Duration < Threshold) return;
        var logger = eventData.Context?.GetService<Microsoft.Extensions.Logging.ILoggerFactory>()?.CreateLogger(nameof(SlowQueryInterceptor));
        logger?.LogWarning("Slow query ({ElapsedMs} ms): {CommandText}", (long)eventData.Duration.TotalMilliseconds, command.CommandText);
    }
}
