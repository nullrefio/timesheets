using Nullref.Timesheets.Infrastructure.Anomaly;

namespace Nullref.Timesheets.Infrastructure.Tests.Anomaly;

/// <summary>The unusual-timesheet rules (Step 40). Pure: no database, no clock.</summary>
public class TimesheetAnomalyDetectorTests
{
    private static readonly DateTimeZone Zone = DateTimeZoneProviders.Tzdb["America/Chicago"];
    private static readonly LocalDate Monday = new(2026, 10, 5);

    private static Instant At(int dayOffset, int hour, int minute = 0)
        => Monday.PlusDays(dayOffset).At(new LocalTime(hour, minute)).InZoneLeniently(Zone).ToInstant();

    private static AnomalyShift Shift(int dayOffset, int startHour, double hours, int breakMinutes = 30, ShiftTypeConstants type = ShiftTypeConstants.Regular)
    {
        var start = At(dayOffset, startHour);
        return new AnomalyShift(Guid.NewGuid(), start, start + Duration.FromMinutes((int)Math.Round(hours * 60)), breakMinutes, type);
    }

    private static AnomalyInput Input(
        IReadOnlyList<AnomalyShift> shifts,
        IReadOnlyList<AnomalyOtherShift>? others = null, IReadOnlyList<AnomalyTemplate>? templates = null, IReadOnlyList<AnomalyPunch>? punches = null,
        IReadOnlyList<AnomalyExpense>? expenses = null, IReadOnlyList<AnomalyLimit>? limits = null, IReadOnlySet<LocalDate>? holidays = null,
        IReadOnlySet<LocalDate>? holidayRates = null, bool overridden = false)
        => new(Zone, shifts, others ?? [], templates ?? [], punches ?? [], expenses ?? [], limits ?? [], holidays ?? new HashSet<LocalDate>(),
            holidayRates ?? new HashSet<LocalDate>(), overridden);

    private static List<AnomalyFlag> Detect(AnomalyInput input) => TimesheetAnomalyDetector.Detect(input).ToList();

    [Fact]
    public void AnOrdinaryWeek_HasNoFlags()
        => Assert.Empty(Detect(Input([Shift(0, 8, 8.5), Shift(1, 8, 8.5), Shift(2, 8, 8.5), Shift(3, 8, 8.5), Shift(4, 8, 8.5)])));

    [Theory]
    [InlineData(16, false)]
    [InlineData(16.5, true)]
    public void AShiftOverSixteenHours_IsAnAlert_ButSixteenExactlyIsNot(double hours, bool flagged)
    {
        var shift = Shift(0, 4, hours);

        var flag = Detect(Input([shift])).SingleOrDefault(x => x.Kind == TimesheetFlagKindConstants.LongShift);

        Assert.Equal(flagged, flag is not null);
        if (flag is not null)
        {
            Assert.Equal(FlagSeverityConstants.Alert, flag.Severity);
            Assert.Equal(shift.Id, flag.ShiftEntryId);
            Assert.Contains("16.5 h", flag.Message);
        }
    }

    [Theory]
    [InlineData(7.5, true)]
    [InlineData(8, false)]
    public void UnderEightHoursBetweenShifts_IsFlagged_OnTheLaterShift(double restHours, bool flagged)
    {
        var first = Shift(0, 7, 12);
        var secondStart = first.End + Duration.FromMinutes((int)Math.Round(restHours * 60));
        var second = new AnomalyShift(Guid.NewGuid(), secondStart, secondStart + Duration.FromHours(8), 30, ShiftTypeConstants.Regular);

        var flag = Detect(Input([second, first])).SingleOrDefault(x => x.Kind == TimesheetFlagKindConstants.ShortRest);

        Assert.Equal(flagged, flag is not null);
        Assert.True(flag is null || flag.ShiftEntryId == second.Id);
    }

    [Fact]
    public void ASixHourShiftWithNoBreak_IsFlagged_ButFiveAndAHalfIsNot_AndNeitherIsOnCall()
    {
        var six = Shift(0, 8, 6, breakMinutes: 0);
        var short5 = Shift(1, 8, 5.5, breakMinutes: 0);
        var onCall = Shift(2, 8, 12, breakMinutes: 0, type: ShiftTypeConstants.OnCall);
        var withBreak = Shift(3, 8, 8, breakMinutes: 30);

        var flags = Detect(Input([six, short5, onCall, withBreak]));

        var flag = Assert.Single(flags);
        Assert.Equal(TimesheetFlagKindConstants.NoBreak, flag.Kind);
        Assert.Equal(six.Id, flag.ShiftEntryId);
    }

    [Fact]
    public void AShiftOverlappingAnotherAssignment_IsAnAlert_NamingThePlace()
    {
        var shift = Shift(1, 8, 8);
        var other = new AnomalyOtherShift(Guid.NewGuid(), "Mercy General", At(1, 14), At(1, 22));

        var flag = Assert.Single(Detect(Input([shift], others: [other])));

        Assert.Equal(TimesheetFlagKindConstants.OverlapsOtherAssignment, flag.Kind);
        Assert.Equal(FlagSeverityConstants.Alert, flag.Severity);
        Assert.Contains("Mercy General", flag.Message);
        Assert.Empty(Detect(Input([shift], others: [new AnomalyOtherShift(Guid.NewGuid(), "Mercy General", At(1, 16, 30), At(1, 22))])));
    }

    [Fact]
    public void ShiftsOnBackToBackAssignments_DoNotOverlap()
    {
        var shift = Shift(1, 8, 8, breakMinutes: 30);
        var other = new AnomalyOtherShift(Guid.NewGuid(), "Mercy General", shift.End, shift.End + Duration.FromHours(4));

        Assert.DoesNotContain(Detect(Input([shift], others: [other])), x => x.Kind == TimesheetFlagKindConstants.OverlapsOtherAssignment);
    }

    [Theory]
    [InlineData(9.6, false)]   // exactly 20% over 8 paid hours
    [InlineData(9.7, true)]
    public void MoreThanTwentyPercentOverTheUsualShift_IsFlagged(double paidHours, bool flagged)
    {
        var template = new AnomalyTemplate("Day shift", ShiftTypeConstants.Regular, 8 * 60, 8 * 60 + 30, 30);
        var shift = Shift(0, 8, paidHours + 0.5, breakMinutes: 30);

        var flag = Detect(Input([shift], templates: [template])).SingleOrDefault(x => x.Kind == TimesheetFlagKindConstants.OverTemplate);

        Assert.Equal(flagged, flag is not null);
    }

    [Fact]
    public void WithNoTemplateOfThatShiftType_NothingIsComparedToATemplate()
    {
        var template = new AnomalyTemplate("Call", ShiftTypeConstants.OnCall, 8 * 60, 4 * 60, 0);

        Assert.DoesNotContain(Detect(Input([Shift(0, 8, 12)], templates: [template])), x => x.Kind == TimesheetFlagKindConstants.OverTemplate);
    }

    [Fact]
    public void APunchOutsideTheFence_IsFlagged_ForThatShiftOnly()
    {
        var inside = Shift(0, 8, 8);
        var outside = Shift(1, 8, 8);
        var punches = new[]
        {
            new AnomalyPunch(inside.Id, ClockLocationConstants.Inside, 20),
            new AnomalyPunch(outside.Id, ClockLocationConstants.Outside, 1840),
            new AnomalyPunch(outside.Id, ClockLocationConstants.NotShared, null),
        };

        var flag = Assert.Single(Detect(Input([inside, outside], punches: punches)));

        Assert.Equal(TimesheetFlagKindConstants.PunchOutsideFence, flag.Kind);
        Assert.Equal(outside.Id, flag.ShiftEntryId);
        Assert.Contains("1,840 m", flag.Message);
    }

    [Fact]
    public void ACredentialOverride_IsANote()
    {
        var flag = Assert.Single(Detect(Input([Shift(0, 8, 8)], overridden: true)));

        Assert.Equal(TimesheetFlagKindConstants.CredentialOverride, flag.Kind);
        Assert.Equal(FlagSeverityConstants.Info, flag.Severity);
    }

    [Fact]
    public void ExpensesOverAnItemLimitOrADayLimit_AreFlagged_OncePerSituation()
    {
        var big = new AnomalyExpense(Guid.NewGuid(), ExpenseTypeConstants.Lodging, Monday, 260m, "Hotel");
        var meal1 = new AnomalyExpense(Guid.NewGuid(), ExpenseTypeConstants.Meals, Monday.PlusDays(1), 40m, "Lunch");
        var meal2 = new AnomalyExpense(Guid.NewGuid(), ExpenseTypeConstants.Meals, Monday.PlusDays(1), 45m, "Dinner");
        var limits = new[] { new AnomalyLimit(ExpenseTypeConstants.Lodging, 200m, null), new AnomalyLimit(ExpenseTypeConstants.Meals, null, 80m) };

        var flags = Detect(Input([Shift(0, 8, 8)], expenses: [big, meal1, meal2], limits: limits));

        Assert.Equal(2, flags.Count);
        Assert.Contains(flags, x => x.ExpenseId == big.Id && x.Message.Contains("$200.00 each"));
        Assert.Contains(flags, x => x.Message.Contains("$85.00 of meals") && x.Message.Contains("$80.00 a day"));
        Assert.All(flags, x => Assert.Equal(TimesheetFlagKindConstants.ExpenseOverPolicy, x.Kind));
    }

    [Fact]
    public void AnExpenseAtTheLimit_IsNotFlagged()
    {
        var expense = new AnomalyExpense(Guid.NewGuid(), ExpenseTypeConstants.Lodging, Monday, 200m, "Hotel");

        Assert.Empty(Detect(Input([Shift(0, 8, 8)], expenses: [expense], limits: [new AnomalyLimit(ExpenseTypeConstants.Lodging, 200m, 200m)])));
    }

    [Fact]
    public void AHolidayShiftWithoutAHolidayRate_IsACheck_AndAWeekendOneIsANote()
    {
        var holiday = Shift(0, 8, 8);
        var saturday = Shift(5, 8, 8);
        var holidays = new HashSet<LocalDate> { Monday };

        var flags = Detect(Input([holiday, saturday], holidays: holidays));

        Assert.Equal(2, flags.Count);
        Assert.Equal(FlagSeverityConstants.Warning, flags.Single(x => x.ShiftEntryId == holiday.Id).Severity);
        Assert.Equal(FlagSeverityConstants.Info, flags.Single(x => x.ShiftEntryId == saturday.Id).Severity);
    }

    [Fact]
    public void WhereTheRateCardHasAHolidayRate_HolidayAndWeekendShiftsAreFine()
    {
        var rates = new HashSet<LocalDate> { Monday, Monday.PlusDays(5) };

        Assert.Empty(Detect(Input([Shift(0, 8, 8), Shift(5, 8, 8)], holidays: new HashSet<LocalDate> { Monday }, holidayRates: rates)));
    }

    [Fact]
    public void TheLocalDay_DecidesWeekendAndHoliday_NotTheUtcDay()
    {
        // 9 pm Friday in Chicago is already Saturday in UTC; it is still a weekday for the facility.
        var fridayEvening = Shift(4, 21, 3, breakMinutes: 0);

        Assert.Empty(Detect(Input([fridayEvening])));
    }

    [Fact]
    public void TheFlags_AreMostSeriousFirst_InAStableOrder_WithStableFingerprints()
    {
        var shifts = new[] { Shift(0, 4, 17, breakMinutes: 0), Shift(2, 8, 8, breakMinutes: 0) };

        var first = Detect(Input(shifts));
        var second = Detect(Input(shifts.Reverse().ToList()));

        Assert.Equal(first.Select(x => x.Fingerprint), second.Select(x => x.Fingerprint));
        Assert.Equal(first.Select(x => x.Severity).OrderByDescending(x => x), first.Select(x => x.Severity));
        Assert.Equal(first.Count, first.Select(x => x.Fingerprint).Distinct().Count());
    }
}
