namespace Nullref.Timesheets.Infrastructure.Tests.PayEngine;

/// <summary>The rate card and helpers shared by the worked examples in <c>docs/pay-rules.md</c> (section 7).</summary>
public abstract class PayTestBase
{
    protected static readonly DateTimeZone Chicago = DateTimeZoneProviders.Tzdb["America/Chicago"];
    protected static readonly LocalDate Monday = new(2026, 10, 5);

    protected static PayRateLine Rate(RateTypeConstants type, decimal pay, decimal bill, LocalDate? from = null, LocalDate? to = null)
        => new(type, pay, bill, from ?? new LocalDate(2020, 1, 1), to);

    /// <summary>Pay / bill per hour: Regular 50/65, Overtime 75/97.50, DoubleTime 100/130, Holiday 80/104, OnCall 10/15, CallBack 90/120, FlatShift 700/900 per shift.</summary>
    protected static List<PayRateLine> StandardCard() =>
    [
        Rate(RateTypeConstants.Regular, 50, 65),
        Rate(RateTypeConstants.Overtime, 75, 97.5m),
        Rate(RateTypeConstants.DoubleTime, 100, 130),
        Rate(RateTypeConstants.Holiday, 80, 104),
        Rate(RateTypeConstants.OnCall, 10, 15),
        Rate(RateTypeConstants.CallBack, 90, 120),
        Rate(RateTypeConstants.FlatShift, 700, 900),
    ];

    protected static LocalDate Day(int offset) => Monday.PlusDays(offset);

    protected static PayShift Shift(LocalDate date, int startHour, int hours, ShiftTypeConstants type = ShiftTypeConstants.Regular, int extraMinutes = 0, int unpaidBreak = 0)
    {
        var start = Chicago.AtStrictly(date.At(new LocalTime(startHour, 0))).ToInstant();
        return new PayShift(Guid.NewGuid(), start, start.Plus(Duration.FromMinutes(hours * 60 + extraMinutes)), unpaidBreak, type);
    }

    protected static List<PayShift> EveryDay(int days, int startHour, int hours)
        => Enumerable.Range(0, days).Select(i => Shift(Day(i), startHour, hours)).ToList();

    protected static PayInput Input(
        OvertimeRuleConstants rule, List<PayShift> shifts, IEnumerable<LocalDate>? holidays = null,
        List<PayRateLine>? rates = null, LocalDate? weekStart = null, decimal? minimumWage = null, int priorPeriodRegularMinutes = 0)
        => new(Chicago, weekStart ?? Monday, rule, shifts, rates ?? StandardCard(), new HashSet<LocalDate>(holidays ?? []), minimumWage, priorPeriodRegularMinutes);

    /// <summary>"Regular:2400m@50/65" for an hourly line, "FlatShift:1u@700/900" for a flat one: the engine's lines in order.</summary>
    protected static string Describe(PayResult result)
        => string.Join(";", result.Lines.Select(l =>
            $"{l.RateType}:{(PayCalculator.IsUnitBased(l.RateType) ? l.Units + "u" : l.Minutes + "m")}@{l.PayRate}/{l.BillRate}"));

    protected static void AssertResult(PayResult result, decimal pay, decimal bill, string lines)
    {
        Assert.Equal(lines, Describe(result));
        Assert.Equal(pay, result.TotalPay);
        Assert.Equal(bill, result.TotalBill);
    }
}
