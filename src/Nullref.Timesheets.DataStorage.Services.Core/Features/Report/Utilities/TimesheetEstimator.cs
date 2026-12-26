using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Utilities;

/// <summary>What a timesheet that has not been approved yet is worth: its paid minutes at the assignment's regular rate.</summary>
public sealed record SheetEstimate(int Minutes, decimal Bill, decimal Pay);

/// <summary>A timesheet to estimate: its id, assignment and week.</summary>
public sealed record EstimateRequest(Guid TimesheetId, Guid AssignmentId, DateOnly WeekStart);

/// <summary>
/// A quick value for timesheets the pay engine has not run on (it only runs at approval): every effective shift counted at the regular rate of the rate card
/// in force that week. Overtime and premium rates, holiday rates and stipends are left out, so it is a floor, not the amount that will be billed. Used by the
/// overview's cash forecast and revenue-at-risk cards; never written anywhere.
/// </summary>
public static class TimesheetEstimator
{
    public static async Task<Dictionary<Guid, SheetEstimate>> Estimate(DataContext context, IReadOnlyCollection<EstimateRequest> sheets)
    {
        var result = new Dictionary<Guid, SheetEstimate>();
        if (sheets.Count == 0)
            return result;

        var ids = sheets.Select(x => x.TimesheetId).ToList();
        var entries = (await context.ShiftEntry.AsNoTracking().Where(x => ids.Contains(x.TimesheetId)).ToListAsync())
            .GroupBy(x => x.TimesheetId)
            .ToDictionary(g => g.Key, g => g.Effective().Sum(e => FacilityCalendar.PaidMinutes(e.StartTimestamp, e.EndTimestamp, e.UnpaidBreakMinutes)));

        var assignmentIds = sheets.Select(x => x.AssignmentId).Distinct().ToList();
        var rates = (await context.RateLine
                .AsNoTracking()
                .Where(x => x.RateType == RateTypeConstants.Regular && assignmentIds.Contains(x.RateCard.AssignmentId))
                .Select(x => new RegularRate(x.RateCard.AssignmentId, x.RateCard.EffectiveFrom, x.RateCard.EffectiveTo, x.BillRate, x.PayRate))
                .ToListAsync())
            .GroupBy(x => x.AssignmentId)
            .ToDictionary(g => g.Key, g => g.ToList());

        foreach (var sheet in sheets)
        {
            var minutes = Math.Max(0, entries.GetValueOrDefault(sheet.TimesheetId));
            var rate = rates.TryGetValue(sheet.AssignmentId, out var list) ? RateFor(list, sheet.WeekStart) : null;
            result[sheet.TimesheetId] = new SheetEstimate(
                minutes,
                rate is null ? 0m : Math.Round(minutes / 60m * rate.BillRate, 2),
                rate is null ? 0m : Math.Round(minutes / 60m * rate.PayRate, 2));
        }

        return result;
    }

    /// <summary>The rate card in force on the week's first day, else the most recent one that started before it, else the earliest.</summary>
    private static RegularRate? RateFor(List<RegularRate> rates, DateOnly week)
        => rates.Where(x => x.From <= week && (x.To is null || x.To >= week)).OrderByDescending(x => x.From).FirstOrDefault()
            ?? rates.Where(x => x.From <= week).OrderByDescending(x => x.From).FirstOrDefault()
            ?? rates.OrderBy(x => x.From).FirstOrDefault();

    private sealed record RegularRate(Guid AssignmentId, DateOnly From, DateOnly? To, decimal BillRate, decimal PayRate);
}
