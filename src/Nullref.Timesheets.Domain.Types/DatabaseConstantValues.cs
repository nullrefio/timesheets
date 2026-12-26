namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// Database-wide names that more than one layer needs to agree on.
/// </summary>
public static class DatabaseConstantValues
{
    /// <summary>
    /// The case- and accent-insensitive ICU collation every string column uses (see
    /// <c>DataContext.OnModelCreating</c>). A raw <c>Contains</c>/<c>LIKE</c> against a column with
    /// this collation throws <c>0A000</c> on PostgreSQL - search through <c>ApplySearch()</c> or
    /// <c>WhereContainsCi</c> instead.
    /// </summary>
    public const string CollationName = "ci_collation";

    /// <summary>
    /// Column type for money and rates (PLAN.md D8): USD, two decimals. Everything else that is a
    /// <c>decimal</c> keeps the context-wide <c>numeric(18,4)</c> convention.
    /// </summary>
    public const string MoneyColumnType = "numeric(12,2)";
}
