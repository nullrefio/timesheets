namespace Nullref.Timesheets.Infrastructure.Tests.PayEngine;

/// <summary>Examples 18-29 of <c>docs/pay-rules.md</c> section 7: the state presets, the weekly rule inside California, and the 8/80 period.</summary>
public class OvertimeRuleTests : PayTestBase
{
    private const decimal MinimumWage = 12.00m;

    /// <summary>Regular 15.00 / 20.00 with no overtime line, so overtime is derived at 1.5 times: 22.50 / 30.00.</summary>
    private static List<PayRateLine> LowWageCard(decimal pay = 15m, decimal bill = 20m) => [Rate(RateTypeConstants.Regular, pay, bill)];

    private static List<PayShift> DaysOf(params int[] hours)
        => hours.Select((h, i) => Shift(Day(i), 8, h)).ToList();

    [Fact]
    public void Example18_California_SixSevenHourDays_WeeklyOvertimeAfter40()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.CaliforniaDaily, DaysOf(7, 7, 7, 7, 7, 7)));

        AssertResult(result, 2150m, 2795m, "Regular:2400m@50/65;Overtime:120m@75/97.5");
    }

    [Fact]
    public void Example19_California_FiveTenHourDays_DailyOvertimeIsNotCountedAgainAsWeekly()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.CaliforniaDaily, EveryDay(5, 8, 10)));

        AssertResult(result, 2750m, 3575m, "Regular:2400m@50/65;Overtime:600m@75/97.5");
    }

    [Fact]
    public void Example20_Alaska_FourTenHourDaysAndTwoEights_DailyThenWeekly()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.AlaskaDaily, DaysOf(10, 10, 10, 10, 8, 8)));

        AssertResult(result, 3200m, 4160m, "Regular:2400m@50/65;Overtime:960m@75/97.5");
    }

    [Fact]
    public void Example21_Alaska_TwelveHourDay_OvertimeButNoDoubleTime()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.AlaskaDaily, [Shift(Day(2), 6, 12)]));

        AssertResult(result, 700m, 910m, "Regular:480m@50/65;Overtime:240m@75/97.5");
    }

    [Fact]
    public void Example22_Colorado_ThirteenHourDay_OneHourOvertime()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.ColoradoDaily, [Shift(Day(2), 6, 13)]));

        AssertResult(result, 675m, 877.5m, "Regular:720m@50/65;Overtime:60m@75/97.5");
    }

    [Fact]
    public void Example23_Colorado_TwelveHourNightThenEightMorning_ConsecutiveHoursPastTwelveAreOvertime()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.ColoradoDaily, [Shift(Day(0), 19, 12), Shift(Day(1), 7, 8)]));

        AssertResult(result, 1200m, 1560m, "Regular:720m@50/65;Overtime:480m@75/97.5");
    }

    [Fact]
    public void Example24_Colorado_ABreakBetweenShifts_EndsTheRun()
    {
        // 7 pm to 3 am, then 4 am to noon: an hour apart. Back to back they would be a 16-hour run; with the gap each run is 8 hours and each day under 12.
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.ColoradoDaily, [Shift(Day(0), 19, 8), Shift(Day(1), 4, 8)]));

        AssertResult(result, 800m, 1040m, "Regular:960m@50/65");
    }

    [Fact]
    public void Example25_Colorado_FourThirteenHourDays_DailyThenWeeklyWithoutCountingTwice()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.ColoradoDaily, DaysOf(13, 13, 13, 13)));

        AssertResult(result, 2900m, 3770m, "Regular:2400m@50/65;Overtime:720m@75/97.5");
    }

    [Fact]
    public void Example26_Nevada_PaidUnderTheThreshold_DailyOvertimeAfterEight()
    {
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.NevadaDaily, DaysOf(10, 10, 10, 10), rates: LowWageCard(), minimumWage: MinimumWage));

        AssertResult(result, 660m, 880m, "Regular:1920m@15/20;Overtime:480m@22.5/30.0");
    }

    [Fact]
    public void Example27_Nevada_PaidAtTheThreshold_OnlyTheWeeklyRuleApplies()
    {
        // 1.5 x 12.00 = 18.00: not under it, so four 10-hour days are 40 regular hours.
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.NevadaDaily, DaysOf(10, 10, 10, 10), rates: LowWageCard(18m, 24m), minimumWage: MinimumWage));

        AssertResult(result, 720m, 960m, "Regular:2400m@18/24");
    }

    [Fact]
    public void Example28_EightEighty_FirstWeekOfThePeriod_DailyOvertimeOnly()
    {
        var shifts = DaysOf(10, 10, 10, 10, 10, 10);

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.EightEighty, shifts));

        AssertResult(result, 3300m, 4290m, "Regular:2880m@50/65;Overtime:720m@75/97.5");
        Assert.Equal(2880, PayCalculator.RegularClassMinutes(Input(OvertimeRuleConstants.EightEighty, shifts)));
    }

    [Fact]
    public void Example29_EightEighty_SecondWeek_RegularHoursPast80InThePeriodAreOvertime()
    {
        // The first week had 48 regular hours (example 28), so 32 are left before 80.
        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.EightEighty, DaysOf(10, 10, 10, 10, 10, 10), priorPeriodRegularMinutes: 2880));

        AssertResult(result, 3700m, 4810m, "Regular:1920m@50/65;Overtime:1680m@75/97.5");
    }

    [Fact]
    public void NevadaWithoutTheMinimumWageSetting_IsAnErrorNotAGuess()
    {
        Assert.Throws<InvalidOperationException>(() => PayCalculator.Calculate(Input(OvertimeRuleConstants.NevadaDaily, DaysOf(10))));
    }

    [Fact]
    public void OnCallHours_AreOutsideEveryThreshold()
    {
        var shifts = new List<PayShift> { Shift(Day(0), 7, 12), Shift(Day(0), 19, 4, ShiftTypeConstants.OnCall), Shift(Day(0), 23, 8) };

        var result = PayCalculator.Calculate(Input(OvertimeRuleConstants.ColoradoDaily, shifts));

        // The on-call hours are paid at their own rate and count for nothing; the two regular shifts are 20 hours on one day, so the second one's 8 are past the daily 12.
        Assert.Contains("Overtime:480m", Describe(result));
        Assert.Contains("OnCall:240m", Describe(result));
    }

    [Theory]
    [InlineData(OvertimeRuleConstants.None, 1)]
    [InlineData(OvertimeRuleConstants.Weekly40, 1)]
    [InlineData(OvertimeRuleConstants.CaliforniaDaily, 3)]
    [InlineData(OvertimeRuleConstants.AlaskaDaily, 2)]
    [InlineData(OvertimeRuleConstants.ColoradoDaily, 3)]
    [InlineData(OvertimeRuleConstants.NevadaDaily, 3)]
    [InlineData(OvertimeRuleConstants.EightEighty, 2)]
    public void EveryPreset_DescribesItselfFromItsDefinition(OvertimeRuleConstants rule, int expectedLines)
    {
        var lines = OvertimeRules.Describe(rule);

        Assert.Equal(expectedLines, lines.Count);
        Assert.All(lines, x => Assert.DoesNotContain("not implemented", x, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void TheDescriptions_NameTheThresholdsThatTheEngineUses()
    {
        Assert.Contains("8 to 12", OvertimeRules.Describe(OvertimeRuleConstants.CaliforniaDaily)[0]);
        Assert.Contains("12 of unbroken work", OvertimeRules.Describe(OvertimeRuleConstants.ColoradoDaily)[1]);
        Assert.Contains("80 regular hours in the 14-day period", OvertimeRules.Describe(OvertimeRuleConstants.EightEighty)[1]);
        Assert.Contains("1.5 times the Nevada minimum wage", OvertimeRules.Describe(OvertimeRuleConstants.NevadaDaily)[2]);
    }

    [Fact]
    public void EveryPreset_HasAWorkedExample_ThatTheEngineAgreesWith()
    {
        foreach (var rule in OvertimeRules.Presets)
        {
            var example = OvertimeRules.ExampleFor(rule);

            Assert.NotEmpty(example.Result);
            var worked = example.Shifts.Sum(s => s.Hours) * 60;
            Assert.Equal(worked, example.Result.Sum(x => x.Minutes));
        }
    }

    [Theory]
    [InlineData(OvertimeRuleConstants.None, "Regular:3000m")]
    [InlineData(OvertimeRuleConstants.Weekly40, "Regular:2400m;Overtime:600m")]
    [InlineData(OvertimeRuleConstants.CaliforniaDaily, "Regular:2400m;Overtime:1080m;DoubleTime:120m")]
    [InlineData(OvertimeRuleConstants.AlaskaDaily, "Regular:2400m;Overtime:960m")]
    [InlineData(OvertimeRuleConstants.ColoradoDaily, "Regular:720m;Overtime:480m")]
    [InlineData(OvertimeRuleConstants.NevadaDaily, "Regular:1920m;Overtime:480m")]
    [InlineData(OvertimeRuleConstants.EightEighty, "Regular:1920m;Overtime:1680m")]
    public void TheWorkedExamplesOnThePayRulesPage_AreThese(OvertimeRuleConstants rule, string expected)
    {
        var result = string.Join(";", OvertimeRules.ExampleFor(rule).Result.Select(x => $"{x.RateType}:{x.Minutes}m"));

        Assert.Equal(expected, result);
    }

    [Fact]
    public void ThePresets_AreAppendOnly_WithTheirContractualNumbers()
    {
        Assert.Equal(3, (int)OvertimeRuleConstants.CaliforniaDaily);
        Assert.Equal(4, (int)OvertimeRuleConstants.AlaskaDaily);
        Assert.Equal(5, (int)OvertimeRuleConstants.ColoradoDaily);
        Assert.Equal(6, (int)OvertimeRuleConstants.NevadaDaily);
        Assert.Equal(7, (int)OvertimeRuleConstants.EightEighty);
        Assert.True(OvertimeRules.NeedsPeriodAnchor(OvertimeRuleConstants.EightEighty));
        Assert.False(OvertimeRules.NeedsPeriodAnchor(OvertimeRuleConstants.Weekly40));
        Assert.True(OvertimeRules.NeedsMinimumWage(OvertimeRuleConstants.NevadaDaily));
    }
}
