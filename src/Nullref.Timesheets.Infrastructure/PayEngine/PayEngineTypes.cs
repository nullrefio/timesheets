using NodaTime;

namespace Nullref.Timesheets.Infrastructure.PayEngine;

/// <summary>One effective shift handed to the engine. Instants, not local times: elapsed time is what is paid.</summary>
public sealed record PayShift(Guid Id, Instant Start, Instant End, int UnpaidBreakMinutes, ShiftTypeConstants ShiftType);

/// <summary>
/// One rate of a rate card together with the card's dates. The engine picks, per rate type, the line whose
/// dates contain the shift's start date.
/// </summary>
public sealed record PayRateLine(RateTypeConstants RateType, decimal PayRate, decimal BillRate, LocalDate EffectiveFrom, LocalDate? EffectiveTo, StipendUnitConstants? StipendUnit = null);

/// <summary>Everything <see cref="PayCalculator.Calculate"/> needs. No clock, no database.</summary>
/// <param name="Zone">The facility's time zone; every day and week is a local date in it.</param>
/// <param name="WeekStart">The first date of the timesheet week.</param>
/// <param name="Rule">The assignment's overtime rule.</param>
/// <param name="Shifts">The effective shifts only (see <c>docs/pay-rules.md</c> section 6).</param>
/// <param name="Rates">Every rate line of the assignment's rate cards.</param>
/// <param name="Holidays">The facility's holiday dates.</param>
/// <param name="MinimumWage">The dated minimum-wage setting in force for rules that compare the regular rate with it (<see cref="OvertimeRuleConstants.NevadaDaily"/>).</param>
/// <param name="AssignmentStart">The assignment's first day, so a weekly stipend is prorated in a partial first week. Null: the week is whole.</param>
/// <param name="AssignmentEnd">The assignment's last day, for the partial last week.</param>
/// <param name="PriorPeriodRegularMinutes">With a 14-day period rule: regular-class minutes already worked earlier in the same period (the paired week).</param>
public sealed record PayInput(
    DateTimeZone Zone,
    LocalDate WeekStart,
    OvertimeRuleConstants Rule,
    IReadOnlyList<PayShift> Shifts,
    IReadOnlyList<PayRateLine> Rates,
    IReadOnlySet<LocalDate> Holidays,
    decimal? MinimumWage = null,
    int PriorPeriodRegularMinutes = 0,
    LocalDate? AssignmentStart = null,
    LocalDate? AssignmentEnd = null);

/// <summary>
/// One output line: minutes (hourly types) or units (flat types) at one pay rate and one bill rate.
/// Amounts are rounded, half away from zero, per line.
/// </summary>
public sealed record PayLine(
    RateTypeConstants RateType, int Minutes, decimal Units,
    decimal PayRate, decimal BillRate, decimal PayAmount, decimal BillAmount);

public sealed record PayResult(IReadOnlyList<PayLine> Lines)
{
    public decimal TotalPay => Lines.Sum(x => x.PayAmount);
    public decimal TotalBill => Lines.Sum(x => x.BillAmount);
}

/// <summary>
/// The rate card has no line for a rate type the timesheet needs on a date. An error, never a zero rate.
/// </summary>
public sealed class MissingRateException : Exception
{
    public MissingRateException(RateTypeConstants rateType, LocalDate date)
        : base($"No {rateType} rate is in force on {date:yyyy-MM-dd}.")
    {
        RateType = rateType;
        Date = date;
    }

    public RateTypeConstants RateType { get; }
    public LocalDate Date { get; }
}
