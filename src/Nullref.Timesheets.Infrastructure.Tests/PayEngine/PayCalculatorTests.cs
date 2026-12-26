namespace Nullref.Timesheets.Infrastructure.Tests.PayEngine;

/// <summary>Every worked example in <c>docs/pay-rules.md</c> section 7 (1-14; 15-17 are in <see cref="LedgerDeltaTests"/>), plus the engine's edge rules.</summary>
public class PayCalculatorTests : PayTestBase
{
    [Fact]
    public void Example01_FiveEightHourDays_RuleNone_AllRegular()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, EveryDay(5, 8, 8)));

        AssertResult(result, 2000m, 2600m, "Regular:2400m@50/65");
    }

    [Fact]
    public void Example02_SixTenHourDays_RuleNone_NoOvertimeEvenOver40()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, EveryDay(6, 8, 10)));

        AssertResult(result, 3000m, 3900m, "Regular:3600m@50/65");
    }

    [Fact]
    public void Example03_FiveNineHourDays_Weekly40_FiveHoursOvertime()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.Weekly40, EveryDay(5, 8, 9)));

        AssertResult(result, 2375m, 3087.5m, "Regular:2400m@50/65;Overtime:300m@75/97.5");
    }

    [Fact]
    public void Example04_FourteenHourDay_CaliforniaDaily_RegularOvertimeDoubleTime()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.CaliforniaDaily, [Shift(Day(2), 6, 14)]));

        AssertResult(result, 900m, 1170m, "Regular:480m@50/65;Overtime:240m@75/97.5;DoubleTime:120m@100/130");
    }

    [Fact]
    public void Example05_SevenEightHourDays_CaliforniaDaily_SeventhDayIsOvertime()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.CaliforniaDaily, EveryDay(7, 8, 8)));

        AssertResult(result, 3200m, 4160m, "Regular:2400m@50/65;Overtime:960m@75/97.5");
    }

    [Fact]
    public void Example06_SeventhDayOverEightHours_CaliforniaDaily_ExcessIsDoubleTime()
    {
        var shifts = EveryDay(6, 8, 8);
        shifts.Add(Shift(Day(6), 8, 10));

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.CaliforniaDaily, shifts));

        AssertResult(result, 3400m, 4420m, "Regular:2400m@50/65;Overtime:960m@75/97.5;DoubleTime:120m@100/130");
    }

    [Fact]
    public void Example07_HolidayShift_PaidAtTheHolidayRate()
    {
        var weekStart = new LocalDate(2026, 11, 23);
        var thanksgiving = new LocalDate(2026, 11, 26);

        var result = PayCalculator.Calculate(Input(
            OvertimeRuleConstants.None, [Shift(weekStart, 8, 8), Shift(thanksgiving, 8, 8)], [thanksgiving], null, weekStart));

        AssertResult(result, 1040m, 1352m, "Regular:480m@50/65;Holiday:480m@80/104");
    }

    [Fact]
    public void Example08_HolidayHoursCountTowardWeekly40_ButAreNotPaidAsOvertime()
    {
        var shifts = Enumerable.Range(0, 4).Select(i => Shift(Day(i), 8, 10)).ToList();
        shifts.Add(Shift(Day(4), 8, 8));

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.Weekly40, shifts, [Day(4)]));

        AssertResult(result, 2640m, 3432m, "Regular:2400m@50/65;Holiday:480m@80/104");
    }

    [Fact]
    public void Example09_HolidayLongDay_CaliforniaDaily_HigherOfClassRateAndHolidayRate()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.CaliforniaDaily, [Shift(Day(2), 6, 14)], [Day(2)]));

        AssertResult(result, 1160m, 1508m, "DoubleTime:120m@100/130;Holiday:720m@80/104");
    }

    [Fact]
    public void Example10_OnCallCallBackAndFlatShift_AreOutsideTheThresholds()
    {
        var shifts = EveryDay(5, 8, 8);
        shifts.Add(Shift(Day(5), 0, 12, ShiftTypeConstants.OnCall));
        shifts.Add(Shift(Day(5), 14, 2, ShiftTypeConstants.CallBack));
        shifts.Add(Shift(Day(6), 8, 8, ShiftTypeConstants.FlatShift));

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.Weekly40, shifts));

        AssertResult(result, 3000m, 3920m, "Regular:2400m@50/65;OnCall:720m@10/15;CallBack:120m@90/120;FlatShift:1u@700/900");
    }

    [Fact]
    public void Example11_OvernightShiftAcrossTheWeekBoundary_IsFiledByItsStartDate()
    {
        // Sunday 19:00 to Monday 07:00 starts in the week of Monday 5 Oct, so all 12 hours belong to that week.
        var sunday = new LocalDate(2026, 10, 11);
        var start = Chicago.AtStrictly(sunday.At(new LocalTime(19, 0))).ToInstant();
        var shift = new PayShift(Guid.NewGuid(), start, start.Plus(Duration.FromHours(12)), 0, ShiftTypeConstants.Regular);

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.Weekly40, [shift]));

        AssertResult(result, 600m, 780m, "Regular:720m@50/65");
    }

    [Fact]
    public void Example12a_ShiftAcrossTheFallBackHour_Pays13RealHours()
    {
        var start = Chicago.AtStrictly(new LocalDate(2026, 10, 31).At(new LocalTime(19, 0))).ToInstant();
        var end = Chicago.AtStrictly(new LocalDate(2026, 11, 1).At(new LocalTime(7, 0))).ToInstant();
        var shift = new PayShift(Guid.NewGuid(), start, end, 0, ShiftTypeConstants.Regular);

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, [shift], null, null, new LocalDate(2026, 10, 26)));

        AssertResult(result, 650m, 845m, "Regular:780m@50/65");
    }

    [Fact]
    public void Example12b_ShiftAcrossTheSpringForwardHour_Pays11RealHours()
    {
        var start = Chicago.AtStrictly(new LocalDate(2026, 3, 7).At(new LocalTime(19, 0))).ToInstant();
        var end = Chicago.AtStrictly(new LocalDate(2026, 3, 8).At(new LocalTime(7, 0))).ToInstant();
        var shift = new PayShift(Guid.NewGuid(), start, end, 0, ShiftTypeConstants.Regular);

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, [shift], null, null, new LocalDate(2026, 3, 2)));

        AssertResult(result, 550m, 715m, "Regular:660m@50/65");
    }

    [Fact]
    public void Example13_RateChangeMidWeek_SplitsTheLine()
    {
        var rates = StandardCard().Where(x => x.RateType != RateTypeConstants.Regular).ToList();
        rates.Add(Rate(RateTypeConstants.Regular, 50, 65, null, new LocalDate(2026, 10, 7)));
        rates.Add(Rate(RateTypeConstants.Regular, 55, 70, new LocalDate(2026, 10, 8)));

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, EveryDay(5, 8, 8), null, rates));

        AssertResult(result, 2080m, 2680m, "Regular:1440m@50/65;Regular:960m@55/70");
    }

    [Fact]
    public void Example14_RoundingIsHalfAwayFromZero_PerLine()
    {
        var rates = new List<PayRateLine> { Rate(RateTypeConstants.Regular, 10.10m, 14.10m) };

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, [Shift(Day(0), 8, 1, extraMinutes: 15)], null, rates));

        AssertResult(result, 12.63m, 17.63m, "Regular:75m@10.10/14.10");
    }

    [Fact]
    public void NoShifts_NoLines()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.Weekly40, []));

        Assert.Empty(result.Lines);
        Assert.Equal(0m, result.TotalPay);
    }

    [Fact]
    public void UnpaidBreak_IsTakenOffThePaidMinutes()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.None, [Shift(Day(0), 8, 8, unpaidBreak: 30)]));

        AssertResult(result, 375m, 487.5m, "Regular:450m@50/65");
    }

    [Fact]
    public void MissingRegularRate_Throws_NamingTheRate()
    {
        var rates = StandardCard().Where(x => x.RateType != RateTypeConstants.Regular).ToList();

        var exception = Assert.Throws<MissingRateException>(() =>
            PayCalculator.Calculate(Input(OvertimeRuleConstants.None, EveryDay(1, 8, 8), null, rates)));

        Assert.Equal(RateTypeConstants.Regular, exception.RateType);
        Assert.Equal(Day(0), exception.Date);
    }

    [Fact]
    public void MissingOvertimeLine_FallsBackToOneAndAHalfTimesRegular()
    {
        var rates = StandardCard().Where(x => x.RateType != RateTypeConstants.Overtime).ToList();

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.Weekly40, EveryDay(5, 8, 9), null, rates));

        AssertResult(result, 2375m, 3087.5m, "Regular:2400m@50/65;Overtime:300m@75.0/97.5");
    }

    [Theory]
    [InlineData(OvertimeRuleConstants.None)]
    [InlineData(OvertimeRuleConstants.Weekly40)]
    [InlineData(OvertimeRuleConstants.CaliforniaDaily)]
    [InlineData(OvertimeRuleConstants.AlaskaDaily)]
    [InlineData(OvertimeRuleConstants.ColoradoDaily)]
    [InlineData(OvertimeRuleConstants.NevadaDaily)]
    [InlineData(OvertimeRuleConstants.EightEighty)]
    public void PaidMinutes_AreNeverCreatedOrLost(OvertimeRuleConstants rule)
    {
        var shifts = EveryDay(7, 6, 11);

        var result = PayCalculator.Calculate(Input(rule, shifts, minimumWage: 12m, priorPeriodRegularMinutes: 1000));

        var hourly = result.Lines.Where(x => !PayCalculator.IsUnitBased(x.RateType)).Sum(x => x.Minutes);
        Assert.Equal(7 * 11 * 60, hourly);
        Assert.NotEmpty(result.Lines);
    }

    [Fact]
    public void SameInput_GivesTheSameLinesInTheSameOrder()
    {
        var shifts = EveryDay(7, 6, 11);

        var a = Describe(PayCalculator.Calculate(Input(OvertimeRuleConstants.CaliforniaDaily, shifts)));
        var b = Describe(PayCalculator.Calculate(Input(OvertimeRuleConstants.CaliforniaDaily, shifts)));

        Assert.Equal(a, b);
    }
}
