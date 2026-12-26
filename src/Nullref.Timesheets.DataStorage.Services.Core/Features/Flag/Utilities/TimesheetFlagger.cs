using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;
using Nullref.Timesheets.Infrastructure.Anomaly;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Utilities;

/// <summary>Re-evaluates a timesheet's flags. Internal to the service layer (no <c>[CommandMethod]</c>): called on submit and after every recalculation.</summary>
public interface ITimesheetFlagger
{
    Task Refresh(Guid timesheetId);
}

/// <summary>
/// Loads what <see cref="TimesheetAnomalyDetector"/> needs, runs it and brings the <c>timesheet_flag</c> rows into line: new situations are added,
/// situations that are gone are removed, and a situation that is still there keeps its row and so its acknowledgement. Saves.
/// </summary>
[ScopedLifetime]
public class TimesheetFlagger : ServiceBase, ITimesheetFlagger
{
    public TimesheetFlagger(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task Refresh(Guid timesheetId)
    {
        var timesheet = await _context.Timesheet
            .AsNoTracking()
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .FirstOrDefaultAsync(x => x.Id == timesheetId);
        if (timesheet is null)
            return;

        var assignment = timesheet.Assignment;
        var zone = DateTimeZoneProviders.Tzdb[assignment.Facility.TimeZoneId];
        var weekStart = LocalDate.FromDateOnly(timesheet.WeekStart);
        var weekEnd = FacilityCalendar.WeekEndOf(weekStart);

        var entries = (await _context.ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == timesheetId).ToListAsync()).Effective().ToList();
        var shifts = entries
            .Select(x => new AnomalyShift(x.Id, FacilityCalendar.FromUtc(x.StartTimestamp), FacilityCalendar.FromUtc(x.EndTimestamp), x.UnpaidBreakMinutes, x.ShiftType))
            .ToList();

        // The same clinician's other work in the same week (a day either side, so a night shift across the boundary is seen).
        var windowStart = FacilityCalendar.ToInstant(weekStart.PlusDays(-1).AtMidnight(), zone).ToDateTimeUtc();
        var windowEnd = FacilityCalendar.ToInstant(weekEnd.PlusDays(2).AtMidnight(), zone).ToDateTimeUtc();
        // A replaced or voided entry of another timesheet is not time worked, so it must not trigger an overlap: ask the same effective question there.
        var otherEntries = await _context.ShiftEntry
            .AsNoTracking()
            .Where(x => x.Timesheet.Assignment.ClinicianId == assignment.ClinicianId && x.Timesheet.AssignmentId != assignment.Id
                && x.StartTimestamp < windowEnd && x.EndTimestamp > windowStart)
            .Include(x => x.Timesheet).ThenInclude(x => x.Assignment).ThenInclude(x => x.Facility)
            .ToListAsync();
        var others = otherEntries
            .GroupBy(x => x.TimesheetId)
            .SelectMany(g => g.Effective())
            .Select(x => new AnomalyOtherShift(x.Timesheet.AssignmentId, x.Timesheet.Assignment.Facility.Name, FacilityCalendar.FromUtc(x.StartTimestamp), FacilityCalendar.FromUtc(x.EndTimestamp)))
            .ToList();

        var templates = await _context.ShiftTemplate.AsNoTracking().Where(x => x.AssignmentId == assignment.Id)
            .Select(x => new AnomalyTemplate(x.Name, x.ShiftType, x.StartMinute, x.DurationMinutes, x.UnpaidBreakMinutes))
            .ToListAsync();

        var entryIds = entries.Select(x => x.Id).ToList();
        var punches = (await _context.ClockPunch.AsNoTracking()
                .Where(x => x.ShiftEntryId != null && entryIds.Contains(x.ShiftEntryId.Value))
                .Select(x => new { ShiftEntryId = x.ShiftEntryId!.Value, x.LocationStatus, x.DistanceMeters })
                .ToListAsync())
            .Select(x => new AnomalyPunch(x.ShiftEntryId, x.LocationStatus, x.DistanceMeters))
            .ToList();

        var expenses = DerivedTotals.EffectiveExpenses(await _context.Expense.AsNoTracking().Where(x => x.TimesheetId == timesheetId).ToListAsync())
            .Select(x => new AnomalyExpense(x.Id, x.ExpenseType, LocalDate.FromDateOnly(x.ExpenseDate), x.PayAmount, x.Description))
            .ToList();

        var limits = await _context.ExpensePolicy.AsNoTracking()
            .Where(x => x.FacilityId == assignment.FacilityId && (x.MaxPerItem != null || x.MaxPerDay != null))
            .Select(x => new AnomalyLimit(x.ExpenseType, x.MaxPerItem, x.MaxPerDay))
            .ToListAsync();

        var from = timesheet.WeekStart.AddDays(-1);
        var to = timesheet.WeekStart.AddDays(8);
        var holidays = (await _context.Holiday.AsNoTracking().Where(x => x.FacilityId == assignment.FacilityId && x.Date >= from && x.Date <= to).Select(x => x.Date).ToListAsync())
            .Select(LocalDate.FromDateOnly).ToHashSet();

        var holidayLines = (await _context.RateCard.AsNoTracking()
                .Where(x => x.AssignmentId == assignment.Id && x.RateLineList.Any(l => l.RateType == RateTypeConstants.Holiday))
                .Select(x => new { x.EffectiveFrom, x.EffectiveTo })
                .ToListAsync());
        var rateDates = new HashSet<LocalDate>();
        for (var day = weekStart.PlusDays(-1); day <= weekEnd.PlusDays(1); day = day.PlusDays(1))
            if (holidayLines.Any(c => c.EffectiveFrom <= day.ToDateOnly() && (c.EffectiveTo == null || c.EffectiveTo >= day.ToDateOnly())))
                rateDates.Add(day);

        var overridden = await _context.ApprovalEvent.AsNoTracking()
            .AnyAsync(x => x.TimesheetId == timesheetId && x.EventType == ApprovalEventTypeConstants.CredentialOverride);

        var wanted = TimesheetAnomalyDetector.Detect(new AnomalyInput(zone, shifts, others, templates, punches, expenses, limits, holidays, rateDates, overridden));

        var existing = await _context.TimesheetFlag.Where(x => x.TimesheetId == timesheetId).ToListAsync();
        foreach (var flag in existing.Where(x => wanted.All(w => w.Fingerprint != x.Fingerprint)))
            _context.TimesheetFlag.Remove(flag);

        foreach (var flag in wanted)
        {
            var row = existing.FirstOrDefault(x => x.Fingerprint == flag.Fingerprint);
            if (row is null)
            {
                row = new DbEntity.TimesheetFlag { TimesheetId = timesheetId, Fingerprint = flag.Fingerprint };
                _context.TimesheetFlag.Add(row);
            }

            row.Kind = flag.Kind;
            row.Severity = flag.Severity;
            row.ShiftEntryId = flag.ShiftEntryId;
            row.ExpenseId = flag.ExpenseId;
            row.Message = flag.Message.Length > DbEntity.TimesheetFlag.MaxLengthValues.Message ? flag.Message[..DbEntity.TimesheetFlag.MaxLengthValues.Message] : flag.Message;
        }

        await _context.SaveChangesAsync();
    }
}
