namespace Nullref.Timesheets.Infrastructure.Tests.PayEngine;

/// <summary>Examples 30-34 of <c>docs/pay-rules.md</c> section 7: meals, housing and per diem allowances.</summary>
public class StipendTests : PayTestBase
{
    private static PayRateLine Stipend(RateTypeConstants type, decimal pay, decimal bill, StipendUnitConstants unit, LocalDate? from = null, LocalDate? to = null)
        => new(type, pay, bill, from ?? new LocalDate(2020, 1, 1), to, unit);

    private static List<PayRateLine> CardWith(params PayRateLine[] stipends) => [.. StandardCard(), .. stipends];

    private static PayInput WithAssignment(List<PayShift> shifts, List<PayRateLine> rates, LocalDate? start = null, LocalDate? end = null)
        => Input(OvertimeRuleConstants.None, shifts, rates: rates) with { AssignmentStart = start, AssignmentEnd = end };

    [Fact]
    public void Example30_MealsStipend_OneUnitForEachDayWithAWorkedShift_NotForAnOnCallDay()
    {
        var shifts = EveryDay(5, 8, 8);
        shifts.Add(Shift(Day(5), 8, 12, ShiftTypeConstants.OnCall));

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, shifts, rates: CardWith(Stipend(RateTypeConstants.MealsStipend, 60, 75, StipendUnitConstants.Day))));

        AssertResult(result, 2420m, 3155m, "Regular:2400m@50/65;OnCall:720m@10/15;MealsStipend:5u@60/75");
    }

    [Fact]
    public void Example31_HousingStipend_ByTheWeek_IsOneUnitForAWholeWeek()
    {
        var result = PayCalculator.Calculate(WithAssignment(EveryDay(3, 8, 8), CardWith(Stipend(RateTypeConstants.HousingStipend, 700, 875, StipendUnitConstants.Week)),
            new LocalDate(2026, 9, 1), new LocalDate(2026, 12, 31)));

        AssertResult(result, 1900m, 2435m, "Regular:1440m@50/65;HousingStipend:1u@700/875");
    }

    [Fact]
    public void Example32_HousingStipend_ByTheWeek_IsProratedInAPartialFirstWeek()
    {
        // The assignment starts on Wednesday: 5 of 7 days, so 5/7 of 700.00 is 500.00 and of 875.00 is 625.00.
        var result = PayCalculator.Calculate(WithAssignment([Shift(Day(2), 8, 8), Shift(Day(3), 8, 8)], CardWith(Stipend(RateTypeConstants.HousingStipend, 700, 875, StipendUnitConstants.Week)),
            Day(2), new LocalDate(2026, 12, 31)));

        var line = Assert.Single(result.Lines, x => x.RateType == RateTypeConstants.HousingStipend);
        Assert.Equal(5m / 7m, line.Units);
        Assert.Equal(500m, line.PayAmount);
        Assert.Equal(625m, line.BillAmount);
    }

    [Fact]
    public void Example33_HousingStipend_ByTheWeek_IsProratedInAPartialLastWeek()
    {
        // The assignment ends on Tuesday: 2 of 7 days.
        var result = PayCalculator.Calculate(WithAssignment([Shift(Day(0), 8, 8), Shift(Day(1), 8, 8)], CardWith(Stipend(RateTypeConstants.HousingStipend, 700, 875, StipendUnitConstants.Week)),
            new LocalDate(2026, 9, 1), Day(1)));

        var line = Assert.Single(result.Lines, x => x.RateType == RateTypeConstants.HousingStipend);
        Assert.Equal(2m / 7m, line.Units);
        Assert.Equal(200m, line.PayAmount);
        Assert.Equal(250m, line.BillAmount);
    }

    [Fact]
    public void Example34_PerDiem_UsesTheRateInForceOnEachDay()
    {
        var rates = CardWith(
            Stipend(RateTypeConstants.PerDiem, 150, 190, StipendUnitConstants.Day, to: Day(1)),
            Stipend(RateTypeConstants.PerDiem, 170, 210, StipendUnitConstants.Day, from: Day(2)));

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, EveryDay(4, 8, 8), rates: rates));

        AssertResult(result, 2240m, 2880m, "Regular:1920m@50/65;PerDiem:2u@150/190;PerDiem:2u@170/210");
    }

    [Fact]
    public void NoStipendRateLine_MeansNoStipend_AndNoWorkedDayMeansNoStipend()
    {
        var withoutRate = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, EveryDay(2, 8, 8)));
        var withoutWork = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, [Shift(Day(0), 8, 8, ShiftTypeConstants.OnCall)],
            rates: CardWith(Stipend(RateTypeConstants.MealsStipend, 60, 75, StipendUnitConstants.Day), Stipend(RateTypeConstants.HousingStipend, 700, 875, StipendUnitConstants.Week))));

        Assert.DoesNotContain(withoutRate.Lines, x => PayCalculator.IsStipend(x.RateType));
        Assert.DoesNotContain(withoutWork.Lines, x => PayCalculator.IsStipend(x.RateType));
    }

    [Fact]
    public void Stipends_AreNonTaxable_AndWagesAreNot()
    {
        Assert.All(PayCalculator.StipendTypes, t => Assert.True(PayCalculator.IsNonTaxable(t)));
        Assert.All(new[] { RateTypeConstants.Regular, RateTypeConstants.Overtime, RateTypeConstants.FlatShift, RateTypeConstants.OnCall }, t => Assert.False(PayCalculator.IsNonTaxable(t)));
        Assert.Equal(9, (int)RateTypeConstants.MealsStipend);
        Assert.Equal(10, (int)RateTypeConstants.HousingStipend);
        Assert.Equal(11, (int)RateTypeConstants.PerDiem);
    }
}
