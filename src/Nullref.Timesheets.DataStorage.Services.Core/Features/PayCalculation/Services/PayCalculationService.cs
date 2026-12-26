using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;
using Nullref.Timesheets.Infrastructure.PayEngine;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Services;

/// <summary>
/// Runs the pay engine for a timesheet and stores the result. Called on every approval and every approved
/// correction; never by hand, never exposed as an API operation.
/// </summary>
/// <remarks>
/// Internal to the service layer, so no <c>[CommandMethod]</c>. The rules live in
/// <see cref="PayCalculator"/> (specified in <c>docs/pay-rules.md</c>); this class only loads the inputs and
/// replaces the stored lines.
/// </remarks>
public interface IPayCalculationService
{
    Task CalculateTimesheet(Guid timesheetId);

    /// <returns>The pay the engine works out for the timesheet as it stands, not stored; null when it cannot be worked out yet.</returns>
    Task<PayResult?> Project(Guid timesheetId);
}

[ScopedLifetime]
public class PayCalculationService : ServiceBase, IPayCalculationService
{
    private readonly ITimesheetFlagger _flagger;

    public PayCalculationService(IServiceConfiguration serviceConfiguration, ITimesheetFlagger flagger)
        : base(serviceConfiguration)
    {
        _flagger = flagger.ThrowIfArgumentNull();
    }

    public async Task CalculateTimesheet(Guid timesheetId)
    {
        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        var result = await Compute(timesheet);

        var existing = await _context.CalculatedLine.Where(x => x.TimesheetId == timesheetId).ToListAsync();
        _context.CalculatedLine.RemoveRange(existing);

        var order = 0;
        foreach (var line in result.Lines)
        {
            _context.CalculatedLine.Add(new DbEntity.CalculatedLine
            {
                TimesheetId = timesheetId,
                RateType = line.RateType,
                Minutes = line.Minutes,
                Units = line.Units,
                PayRate = line.PayRate,
                BillRate = line.BillRate,
                PayAmount = line.PayAmount,
                BillAmount = line.BillAmount,
                SortOrder = order++,
            });
        }

        await _context.SaveChangesAsync();

        // A recalculation is when the effective time changed, so the flags are re-evaluated with it.
        await _flagger.Refresh(timesheetId);
    }

    /// <summary>
    /// What the pay engine would work out for the timesheet as it stands now, without storing it, or null when it cannot be worked out yet
    /// (no rate card line for a kind of pay worked, or an assignment set-up the engine needs and does not have). Used to show a clinician what a
    /// week that is not approved is worth.
    /// </summary>
    public async Task<PayResult?> Project(Guid timesheetId)
    {
        var timesheet = await _context.Timesheet
            .AsNoTracking()
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == timesheetId)
            .ThrowIfNotFoundAsync(nameof(_context.Timesheet));

        try
        {
            return await Compute(timesheet);
        }
        catch (RequestValidationException)
        {
            return null;
        }
    }

    private async Task<PayResult> Compute(DbEntity.Timesheet timesheet)
    {
        var timesheetId = timesheet.Id;
        var assignment = timesheet.Assignment;
        var weekStart = LocalDate.FromDateOnly(timesheet.WeekStart);
        var weekEnd = FacilityCalendar.WeekEndOf(weekStart);

        var entries = await _context.ShiftEntry
            .AsNoTracking()
            .Where(x => x.TimesheetId == timesheetId)
            .ToListAsync();

        var shifts = entries.Effective()
            .Select(x => new PayShift(
                x.Id, FacilityCalendar.FromUtc(x.StartTimestamp), FacilityCalendar.FromUtc(x.EndTimestamp), x.UnpaidBreakMinutes, x.ShiftType))
            .ToList();

        var rates = (await _context.RateCard
                .AsNoTracking()
                .Include(x => x.RateLineList)
                .Where(x => x.AssignmentId == assignment.Id)
                .ToListAsync())
            .SelectMany(card => card.RateLineList.Select(line => new PayRateLine(
                line.RateType, line.PayRate, line.BillRate,
                LocalDate.FromDateOnly(card.EffectiveFrom),
                card.EffectiveTo is null ? null : LocalDate.FromDateOnly(card.EffectiveTo.Value),
                line.StipendUnit)))
            .ToList();

        var from = weekStart.ToDateOnly();
        var to = weekEnd.ToDateOnly();
        var holidays = (await _context.Holiday
                .AsNoTracking()
                .Where(x => x.FacilityId == assignment.FacilityId && x.Date >= from && x.Date <= to)
                .Select(x => x.Date)
                .ToListAsync())
            .Select(LocalDate.FromDateOnly)
            .ToHashSet();

        var zone = DateTimeZoneProviders.Tzdb[assignment.Facility.TimeZoneId];

        decimal? minimumWage = null;
        if (OvertimeRules.NeedsMinimumWage(assignment.OvertimeRule))
        {
            minimumWage = await OvertimeWages.Resolve(_context, DbEntity.OvertimeWageSetting.NevadaMinimumWage, timesheet.WeekStart);
            if (minimumWage is null)
                throw new RequestValidationException(nameof(timesheetId), "The Nevada minimum wage is not set up, so this assignment's overtime cannot be worked out.");
        }

        var priorPeriodMinutes = await PriorPeriodRegularMinutes(assignment, timesheet, weekStart, zone);

        PayResult result;
        try
        {
            result = PayCalculator.Calculate(new PayInput(zone, weekStart, assignment.OvertimeRule, shifts, rates, holidays, minimumWage, priorPeriodMinutes,
                LocalDate.FromDateOnly(assignment.StartDate), LocalDate.FromDateOnly(assignment.EndDate)));
        }
        catch (MissingRateException e)
        {
            throw new RequestValidationException(nameof(timesheetId), $"{e.Message} Add it to the assignment's rate card first.");
        }

        return result;
    }

    /// <summary>
    /// For the 8/80 rule: the regular minutes the first week of the 14-day period already used, when this is the second week. The first week counts
    /// as it stands now, so a correction to it after the second week was approved shows up when the second week is next calculated.
    /// </summary>
    private async Task<int> PriorPeriodRegularMinutes(DbEntity.Assignment assignment, DbEntity.Timesheet timesheet, LocalDate weekStart, DateTimeZone zone)
    {
        if (!OvertimeRules.NeedsPeriodAnchor(assignment.OvertimeRule))
            return 0;

        if (assignment.PeriodAnchorDate is null)
            throw new RequestValidationException(nameof(assignment.PeriodAnchorDate), "The assignment needs the date its 14-day period starts. Add it to the assignment first.");

        var days = Period.Between(LocalDate.FromDateOnly(assignment.PeriodAnchorDate.Value), weekStart, PeriodUnits.Days).Days;
        var offset = ((days % OvertimeRuleDefinition.PeriodDays) + OvertimeRuleDefinition.PeriodDays) % OvertimeRuleDefinition.PeriodDays;
        if (offset == 0)
            return 0;
        if (offset != 7)
            throw new RequestValidationException(nameof(assignment.PeriodAnchorDate), "This week does not line up with the assignment's 14-day periods. Check the date the period starts.");

        var priorStart = timesheet.WeekStart.AddDays(-7);
        var prior = await _context.Timesheet
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.AssignmentId == assignment.Id && x.WeekStart == priorStart);
        if (prior is null)
            return 0;

        var entries = await _context.ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == prior.Id).ToListAsync();
        var shifts = entries.Effective()
            .Select(x => new PayShift(x.Id, FacilityCalendar.FromUtc(x.StartTimestamp), FacilityCalendar.FromUtc(x.EndTimestamp), x.UnpaidBreakMinutes, x.ShiftType))
            .ToList();

        return PayCalculator.RegularClassMinutes(new PayInput(zone, LocalDate.FromDateOnly(priorStart), assignment.OvertimeRule, shifts, [], new HashSet<LocalDate>()));
    }
}
