using NodaTime;
using Nullref.Common.ModelBases.Exceptions;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;

/// <summary>
/// The rules every new shift obeys, whether it is an ordinary entry or a correction: it resolves in the
/// facility zone, is filed by its start, stays inside the assignment and overlaps nothing the clinician
/// has already worked.
/// </summary>
public static class ShiftEntryRules
{
    public const int MaxShiftHours = 24;

    /// <summary>
    /// Resolves the facility-local times to instants and checks the shape of the shift and where it is filed.
    /// Needs <c>Assignment.Facility</c> loaded on <paramref name="timesheet"/>.
    /// </summary>
    public static (DateTimeZone Zone, Instant Start, Instant End) Resolve(
        DbEntity.Timesheet timesheet, LocalDateTime localStart, LocalDateTime localEnd, int unpaidBreakMinutes)
    {
        var facility = timesheet.Assignment.Facility;
        var zone = DateTimeZoneProviders.Tzdb[facility.TimeZoneId];

        var start = FacilityCalendar.ToInstant(localStart, zone);
        var end = FacilityCalendar.ToInstant(localEnd, zone);

        if (end <= start)
            throw new RequestValidationException("End", "The shift must end after it starts.");

        if ((end - start) > Duration.FromHours(MaxShiftHours))
            throw new RequestValidationException("End", $"A shift is at most {MaxShiftHours} hours.");

        if (FacilityCalendar.PaidMinutes(start, end, unpaidBreakMinutes) <= 0)
            throw new RequestValidationException("UnpaidBreakMinutes", "The unpaid break must be shorter than the shift.");

        // Filed by the start date, in the facility zone.
        var startDate = start.InZone(zone).Date;
        var weekStart = LocalDate.FromDateOnly(timesheet.WeekStart);
        if (startDate < weekStart || startDate > FacilityCalendar.WeekEndOf(weekStart))
            throw new RequestValidationException("Start", $"The shift starts outside this timesheet's week ({weekStart:yyyy-MM-dd} to {FacilityCalendar.WeekEndOf(weekStart):yyyy-MM-dd}).");

        var assignment = timesheet.Assignment;
        if (startDate.ToDateOnly() < assignment.StartDate || startDate.ToDateOnly() > assignment.EndDate)
            throw new RequestValidationException("Start", "The shift starts outside the assignment dates.");

        return (zone, start, end);
    }

    /// <summary>
    /// Rejects a shift that overlaps another effective shift of the same clinician, on any assignment.
    /// <paramref name="exceptEntryId"/> is the entry being edited; <paramref name="replacedEntryId"/> is the
    /// entry a correction replaces (it stops counting once the correction is approved, so it must not clash).
    /// </summary>
    public static async Task ThrowIfOverlap(
        DataContext context, Guid clinicianId, Guid? exceptEntryId, Guid? replacedEntryId, Instant start, Instant end)
    {
        var startUtc = start.ToDateTimeUtc();
        var endUtc = end.ToDateTimeUtc();

        var clash = await context.ShiftEntry
            .AsNoTracking()
            .Where(x => x.Timesheet.Assignment.ClinicianId == clinicianId && x.Id != exceptEntryId && x.Id != replacedEntryId)
            .Effective(context.ShiftEntry)
            .AnyAsync(x => x.StartTimestamp < endUtc && x.EndTimestamp > startUtc);

        if (clash)
            throw new RequestValidationException("Start", "The shift overlaps another recorded shift.");
    }
}
