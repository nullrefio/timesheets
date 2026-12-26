using System.Globalization;
using NodaTime;

namespace Nullref.Timesheets.Infrastructure.Anomaly;

/// <summary>One effective shift of the timesheet.</summary>
public sealed record AnomalyShift(Guid Id, Instant Start, Instant End, int BreakMinutes, ShiftTypeConstants ShiftType);

/// <summary>A shift the same clinician worked on another assignment this week, for the overlap check.</summary>
public sealed record AnomalyOtherShift(Guid AssignmentId, string Place, Instant Start, Instant End);

/// <summary>One of the assignment's shift templates: when a usual shift starts and how long it lasts.</summary>
public sealed record AnomalyTemplate(string Name, ShiftTypeConstants ShiftType, int StartMinute, int DurationMinutes, int BreakMinutes);

/// <summary>A clock punch tied to one of the shifts.</summary>
public sealed record AnomalyPunch(Guid ShiftEntryId, ClockLocationConstants Location, int? DistanceMeters);

/// <summary>An effective expense.</summary>
public sealed record AnomalyExpense(Guid Id, ExpenseTypeConstants Type, LocalDate Date, decimal Amount, string Description);

/// <summary>The facility's cap for an expense type. A null limit is no limit.</summary>
public sealed record AnomalyLimit(ExpenseTypeConstants Type, decimal? MaxPerItem, decimal? MaxPerDay);

/// <summary>Everything the detector looks at. No clock, no database.</summary>
/// <param name="Zone">The facility's time zone: days, weekends and holidays are local.</param>
/// <param name="HolidayRateDates">Local dates on which the assignment has a Holiday rate line in force.</param>
public sealed record AnomalyInput(
    DateTimeZone Zone,
    IReadOnlyList<AnomalyShift> Shifts,
    IReadOnlyList<AnomalyOtherShift> OtherShifts,
    IReadOnlyList<AnomalyTemplate> Templates,
    IReadOnlyList<AnomalyPunch> Punches,
    IReadOnlyList<AnomalyExpense> Expenses,
    IReadOnlyList<AnomalyLimit> Limits,
    IReadOnlySet<LocalDate> Holidays,
    IReadOnlySet<LocalDate> HolidayRateDates,
    bool CredentialOverridden);

/// <summary>
/// One thing worth a second look. <see cref="Fingerprint"/> names the situation (kind plus the entry or day), so a recalculation can tell
/// "the same flag" from a new one and keep an acknowledgement.
/// </summary>
public sealed record AnomalyFlag(TimesheetFlagKindConstants Kind, FlagSeverityConstants Severity, Guid? ShiftEntryId, Guid? ExpenseId, string Fingerprint, string Message);

/// <summary>
/// Looks for the unusual in a timesheet (PLAN.md Step 40). Pure: the same input always gives the same flags, in a stable order. A flag never
/// stops anything; it asks a person to look.
/// </summary>
public static class TimesheetAnomalyDetector
{
    public const int LongShiftHours = 16;
    public const int MinimumRestHours = 8;
    public const int BreakExpectedAfterHours = 6;
    public const int OverTemplatePercent = 20;

    public static IReadOnlyList<AnomalyFlag> Detect(AnomalyInput input)
    {
        var flags = new List<AnomalyFlag>();
        var ordered = input.Shifts.OrderBy(x => x.Start).ThenBy(x => x.Id).ToList();

        foreach (var shift in ordered)
        {
            var label = Label(shift, input.Zone);
            var elapsed = shift.End - shift.Start;

            if (elapsed > Duration.FromHours(LongShiftHours))
                flags.Add(Flag(TimesheetFlagKindConstants.LongShift, FlagSeverityConstants.Alert, shift.Id, null, shift.Id.ToString(),
                    $"The shift on {label} is {Hours(elapsed)} long. Check that the end time is right."));

            if (shift.ShiftType != ShiftTypeConstants.OnCall && shift.BreakMinutes == 0 && elapsed >= Duration.FromHours(BreakExpectedAfterHours))
                flags.Add(Flag(TimesheetFlagKindConstants.NoBreak, FlagSeverityConstants.Warning, shift.Id, null, shift.Id.ToString(),
                    $"The shift on {label} is {Hours(elapsed)} long with no unpaid break."));

            var template = NearestTemplate(shift, input);
            if (template is not null)
            {
                var paid = FacilityCalendar.PaidMinutes(shift.Start, shift.End, shift.BreakMinutes);
                var usual = Math.Max(1, template.DurationMinutes - template.BreakMinutes);
                if (paid * 100 > usual * (100 + OverTemplatePercent))
                    flags.Add(Flag(TimesheetFlagKindConstants.OverTemplate, FlagSeverityConstants.Warning, shift.Id, null, shift.Id.ToString(),
                        $"The shift on {label} is {Hours(Duration.FromMinutes(paid))} paid, more than {OverTemplatePercent}% over the usual {Hours(Duration.FromMinutes(usual))} ({template.Name})."));
            }

            foreach (var other in input.OtherShifts.Where(o => o.Start < shift.End && shift.Start < o.End).OrderBy(o => o.Start).Take(1))
                flags.Add(Flag(TimesheetFlagKindConstants.OverlapsOtherAssignment, FlagSeverityConstants.Alert, shift.Id, null, $"{shift.Id}|{other.AssignmentId}",
                    $"The shift on {label} overlaps a shift at {other.Place} on {Day(other.Start, input.Zone)}."));

            foreach (var punch in input.Punches.Where(p => p.ShiftEntryId == shift.Id && p.Location == ClockLocationConstants.Outside).Take(1))
                flags.Add(Flag(TimesheetFlagKindConstants.PunchOutsideFence, FlagSeverityConstants.Warning, shift.Id, null, shift.Id.ToString(),
                    punch.DistanceMeters is { } meters
                        ? $"The clock punch for the shift on {label} was {meters:N0} m from the facility, outside its fence."
                        : $"The clock punch for the shift on {label} was outside the facility's fence."));

            var date = shift.Start.InZone(input.Zone).Date;
            if (input.Holidays.Contains(date) && !input.HolidayRateDates.Contains(date))
                flags.Add(Flag(TimesheetFlagKindConstants.HolidayWithoutRate, FlagSeverityConstants.Warning, shift.Id, null, $"{shift.Id}|holiday",
                    $"The shift on {label} is on a facility holiday, but the rate card has no holiday rate."));
            else if (date.DayOfWeek is IsoDayOfWeek.Saturday or IsoDayOfWeek.Sunday && !input.HolidayRateDates.Contains(date))
                flags.Add(Flag(TimesheetFlagKindConstants.HolidayWithoutRate, FlagSeverityConstants.Info, shift.Id, null, $"{shift.Id}|weekend",
                    $"The shift on {label} is on a weekend, and the rate card has no holiday rate to apply."));
        }

        for (var i = 1; i < ordered.Count; i++)
        {
            var rest = ordered[i].Start - ordered[i - 1].End;
            if (rest >= Duration.Zero && rest < Duration.FromHours(MinimumRestHours))
                flags.Add(Flag(TimesheetFlagKindConstants.ShortRest, FlagSeverityConstants.Warning, ordered[i].Id, null, ordered[i].Id.ToString(),
                    $"Only {Hours(rest)} between the shift ending {Label(ordered[i - 1], input.Zone, end: true)} and the one starting {Label(ordered[i], input.Zone)}."));
        }

        if (input.CredentialOverridden)
            flags.Add(Flag(TimesheetFlagKindConstants.CredentialOverride, FlagSeverityConstants.Info, null, null, "credential",
                "Staff cleared a missing or expired credential so this week could be submitted."));

        flags.AddRange(ExpenseFlags(input));

        return flags
            .OrderByDescending(x => x.Severity).ThenBy(x => x.Kind).ThenBy(x => x.Fingerprint, StringComparer.Ordinal)
            .ToList();
    }

    private static IEnumerable<AnomalyFlag> ExpenseFlags(AnomalyInput input)
    {
        foreach (var limit in input.Limits)
        {
            var ofType = input.Expenses.Where(x => x.Type == limit.Type).OrderBy(x => x.Date).ThenBy(x => x.Id).ToList();

            if (limit.MaxPerItem is { } perItem)
                foreach (var expense in ofType.Where(x => x.Amount > perItem))
                    yield return Flag(TimesheetFlagKindConstants.ExpenseOverPolicy, FlagSeverityConstants.Warning, null, expense.Id, expense.Id.ToString(),
                        $"The {Lower(limit.Type)} expense \"{expense.Description}\" ({Money(expense.Amount)}) is over the facility's limit of {Money(perItem)} each.");

            if (limit.MaxPerDay is { } perDay)
                foreach (var day in ofType.GroupBy(x => x.Date).Where(g => g.Sum(x => x.Amount) > perDay))
                    yield return Flag(TimesheetFlagKindConstants.ExpenseOverPolicy, FlagSeverityConstants.Warning, null, day.First().Id, $"{limit.Type}|{day.Key}",
                        $"{Money(day.Sum(x => x.Amount))} of {Lower(limit.Type)} expenses on {day.Key.ToString("ddd MMM d", CultureInfo.InvariantCulture)} is over the facility's limit of {Money(perDay)} a day.");
        }
    }

    /// <summary>The template of the same shift type that starts closest to the shift, if the assignment has any.</summary>
    private static AnomalyTemplate? NearestTemplate(AnomalyShift shift, AnomalyInput input)
    {
        var candidates = input.Templates.Where(t => t.ShiftType == shift.ShiftType).ToList();
        if (candidates.Count == 0)
            return null;

        var start = shift.Start.InZone(input.Zone).LocalDateTime.TimeOfDay;
        var minute = start.Hour * 60 + start.Minute;
        return candidates
            .OrderBy(t => Math.Min(Math.Abs(t.StartMinute - minute), 1440 - Math.Abs(t.StartMinute - minute)))
            .ThenBy(t => t.Name, StringComparer.Ordinal)
            .First();
    }

    private static AnomalyFlag Flag(TimesheetFlagKindConstants kind, FlagSeverityConstants severity, Guid? shiftId, Guid? expenseId, string fingerprint, string message)
        => new(kind, severity, shiftId, expenseId, $"{(int)kind}|{fingerprint}", message);

    private static string Label(AnomalyShift shift, DateTimeZone zone, bool end = false)
        => (end ? shift.End : shift.Start).InZone(zone).LocalDateTime.ToString("ddd MMM d h:mm tt", CultureInfo.InvariantCulture);

    private static string Day(Instant instant, DateTimeZone zone)
        => instant.InZone(zone).LocalDateTime.ToString("ddd MMM d", CultureInfo.InvariantCulture);

    private static string Hours(Duration duration)
        => (duration.TotalMinutes / 60d).ToString("0.#", CultureInfo.InvariantCulture) + " h";

    private static string Money(decimal amount) => "$" + amount.ToString("N2", CultureInfo.InvariantCulture);

    private static string Lower(ExpenseTypeConstants type) => type.ToString().ToLowerInvariant();
}
