using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;

/// <summary>
/// Finds the per-mile rate for an expense date (PLAN.md N12). The most recent <c>mileage_rate</c> row on or before the date wins in each
/// scope; if the table has no default row that early, the built-in IRS business rates apply, so mileage can always be priced.
/// </summary>
public static class MileageRates
{
    /// <summary>The IRS standard business mileage rate, in cents per mile, by the date it took effect (IR-2024-312, IR-2025-128, IR-2026-3).</summary>
    private static readonly (DateOnly From, decimal Cents)[] IrsSchedule =
    [
        (new DateOnly(2024, 1, 1), 67.0m),
        (new DateOnly(2025, 1, 1), 70.0m),
        (new DateOnly(2026, 1, 1), 72.5m),
    ];

    public static decimal IrsCents(DateOnly date)
        => IrsSchedule.Where(x => x.From <= date).Select(x => (decimal?)x.Cents).LastOrDefault() ?? IrsSchedule[0].Cents;

    /// <summary>Dollars per mile for pay (the assignment's rate, else the default) and for billing (the facility's rate, else the default).</summary>
    public static async Task<(decimal PayPerMile, decimal BillPerMile)> Resolve(DataContext context, Guid assignmentId, Guid facilityId, DateOnly date)
    {
        var rows = await context.MileageRate
            .AsNoTracking()
            .Where(x => x.EffectiveFrom <= date
                && (x.Scope == MileageRateScopeConstants.Default
                    || (x.Scope == MileageRateScopeConstants.Facility && x.FacilityId == facilityId)
                    || (x.Scope == MileageRateScopeConstants.Assignment && x.AssignmentId == assignmentId)))
            .ToListAsync();

        decimal? Latest(MileageRateScopeConstants scope)
            => rows.Where(x => x.Scope == scope).OrderByDescending(x => x.EffectiveFrom).Select(x => (decimal?)x.CentsPerMile).FirstOrDefault();

        var fallback = Latest(MileageRateScopeConstants.Default) ?? IrsCents(date);
        var pay = Latest(MileageRateScopeConstants.Assignment) ?? fallback;
        var bill = Latest(MileageRateScopeConstants.Facility) ?? fallback;

        return (pay / 100m, bill / 100m);
    }

    /// <summary>Miles times the per-mile rate, rounded at line level (D8).</summary>
    public static decimal Amount(decimal miles, decimal perMile) => MoneyRounding.Round(miles * perMile);
}
