namespace Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Utilities;

/// <summary>
/// The dated wage a rule compares the regular pay rate with. A <c>overtime_wage_setting</c> row wins; without one the built-in schedule applies, so the
/// Nevada rule can always be calculated. The setting in force on the week's first day applies; before the earliest one, the earliest does.
/// </summary>
public static class OvertimeWages
{
    /// <summary>Nevada minimum wage by the date it took effect: $12.00 from 1 July 2024 (NRS 608.250; the Labor Commissioner's annual bulletin of 29 June 2026 keeps $12.00 from 1 July 2026).</summary>
    private static readonly (DateOnly From, decimal Amount)[] NevadaSchedule = [(new DateOnly(2024, 7, 1), 12.00m)];

    public static async Task<decimal?> Resolve(DataContext context, string key, DateOnly date)
    {
        var rows = await context.OvertimeWageSetting.AsNoTracking().Where(x => x.Key == key).OrderBy(x => x.EffectiveFrom).ToListAsync();
        var schedule = rows.Count > 0
            ? rows.Select(x => (x.EffectiveFrom, x.Amount)).ToList()
            : key == DbEntity.OvertimeWageSetting.NevadaMinimumWage ? NevadaSchedule.ToList() : [];

        if (schedule.Count == 0)
            return null;

        var inForce = schedule.Where(x => x.Item1 <= date).Select(x => (decimal?)x.Item2).LastOrDefault();
        return inForce ?? schedule[0].Item2;
    }
}
