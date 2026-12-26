using NodaTime;

namespace Nullref.Timesheets.Infrastructure.PayEngine;

/// <summary>
/// The pay engine: turns one timesheet's effective shifts into pay and bill lines. A pure function; it is the
/// executable form of <c>docs/pay-rules.md</c>, and every worked example there is a test.
/// </summary>
/// <remarks>
/// Gross hours and amounts only. Tax, withholding and payment belong to the payroll provider. Section numbers
/// in the comments refer to <c>docs/pay-rules.md</c>.
/// </remarks>
public static class PayCalculator
{
    private const decimal OvertimeMultiplier = 1.5m;
    private const decimal DoubleTimeMultiplier = 2.0m;

    private enum PayClass { Regular, Overtime, DoubleTime }

    private sealed record Bucket(RateTypeConstants RateType, decimal PayRate, decimal BillRate)
    {
        public int Minutes { get; set; }
        public decimal Units { get; set; }
        public int FirstSeen { get; init; }
    }

    private sealed record Worked(PayShift Shift, LocalDate Date, int PaidMinutes);

    public static PayResult Calculate(PayInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var buckets = new Dictionary<(RateTypeConstants, decimal, decimal), Bucket>();
        var seen = 0;

        void AddMinutes(RateTypeConstants type, decimal pay, decimal bill, int minutes)
        {
            if (minutes <= 0) return;
            Get(type, pay, bill).Minutes += minutes;
        }

        void AddUnits(RateTypeConstants type, decimal pay, decimal bill, decimal units)
            => Get(type, pay, bill).Units += units;

        Bucket Get(RateTypeConstants type, decimal pay, decimal bill)
        {
            var key = (type, pay, bill);
            if (!buckets.TryGetValue(key, out var bucket))
            {
                bucket = new Bucket(type, pay, bill) { FirstSeen = seen++ };
                buckets[key] = bucket;
            }
            return bucket;
        }

        var worked = input.Shifts
            .OrderBy(x => x.Start).ThenBy(x => x.Id)
            .Select(x => new Worked(x, x.Start.InZone(input.Zone).Date, FacilityCalendar.PaidMinutes(x.Start, x.End, x.UnpaidBreakMinutes)))
            .ToList();

        // ---- Regular-type shifts: classify minutes by the overtime rule, then price them (sections 3, 4) ----
        var regular = worked.Where(x => x.Shift.ShiftType == ShiftTypeConstants.Regular && x.PaidMinutes > 0).ToList();
        foreach (var (shift, segments) in ClassifyWeek(input, regular))
        {
            var holidayEligible = input.Holidays.Contains(shift.Date);

            foreach (var (payClass, minutes) in segments)
            {
                var (type, pay, bill) = PriceClass(input, shift.Date, payClass, holidayEligible);
                AddMinutes(type, pay, bill, minutes);
            }
        }

        // ---- On-call, call-back and flat shifts: own rate, outside every threshold (section 2) ----
        foreach (var shift in worked)
        {
            switch (shift.Shift.ShiftType)
            {
                case ShiftTypeConstants.OnCall:
                    AddHourly(RateTypeConstants.OnCall, shift);
                    break;
                case ShiftTypeConstants.CallBack:
                    AddHourly(RateTypeConstants.CallBack, shift);
                    break;
                case ShiftTypeConstants.FlatShift:
                    {
                        var rate = Lookup(input, RateTypeConstants.FlatShift, shift.Date);
                        AddUnits(RateTypeConstants.FlatShift, rate.PayRate, rate.BillRate, 1);
                        break;
                    }
            }
        }

        // One FlatDay unit per distinct local date that has a flat-day shift.
        foreach (var date in worked.Where(x => x.Shift.ShiftType == ShiftTypeConstants.FlatDay).Select(x => x.Date).Distinct().Order())
        {
            var rate = Lookup(input, RateTypeConstants.FlatDay, date);
            AddUnits(RateTypeConstants.FlatDay, rate.PayRate, rate.BillRate, 1);
        }

        // ---- Stipends: per worked day, or per week, from the rate card; no rate line means no stipend (section 2a) ----
        var workedDays = worked
            .Where(x => x.Shift.ShiftType != ShiftTypeConstants.OnCall && (x.PaidMinutes > 0 || x.Shift.ShiftType is ShiftTypeConstants.FlatShift or ShiftTypeConstants.FlatDay))
            .Select(x => x.Date)
            .Distinct()
            .Order()
            .ToList();
        if (workedDays.Count > 0)
        {
            foreach (var type in StipendTypes)
            {
                if (Find(input, type, workedDays[0]) is { StipendUnit: StipendUnitConstants.Week } weekly)
                    AddUnits(type, weekly.PayRate, weekly.BillRate, WeekFraction(input));
                else
                    foreach (var date in workedDays)
                        if (Find(input, type, date) is { } daily && daily.StipendUnit != StipendUnitConstants.Week)
                            AddUnits(type, daily.PayRate, daily.BillRate, 1);
            }
        }

        void AddHourly(RateTypeConstants type, Worked shift)
        {
            if (shift.PaidMinutes <= 0) return;
            var rate = Lookup(input, type, shift.Date);
            AddMinutes(type, rate.PayRate, rate.BillRate, shift.PaidMinutes);
        }

        // ---- Lines: one per (rate type, pay rate, bill rate), rounded per line (section 5) ----
        var lines = buckets.Values
            .Where(x => x.Minutes > 0 || x.Units > 0)
            .OrderBy(x => x.RateType).ThenBy(x => x.FirstSeen)
            .Select(x => IsUnitBased(x.RateType)
                ? new PayLine(x.RateType, 0, x.Units, x.PayRate, x.BillRate,
                    MoneyRounding.ForUnits(x.Units, x.PayRate), MoneyRounding.ForUnits(x.Units, x.BillRate))
                : new PayLine(x.RateType, x.Minutes, 0, x.PayRate, x.BillRate,
                    MoneyRounding.ForMinutes(x.Minutes, x.PayRate), MoneyRounding.ForMinutes(x.Minutes, x.BillRate)))
            .ToList();

        return new PayResult(lines);
    }

    /// <summary>The three allowances, in the order their lines are written.</summary>
    public static readonly IReadOnlyList<RateTypeConstants> StipendTypes = [RateTypeConstants.MealsStipend, RateTypeConstants.HousingStipend, RateTypeConstants.PerDiem];

    public static bool IsStipend(RateTypeConstants type) => StipendTypes.Contains(type);

    /// <summary>True for a type paid per unit (a shift, a day, a week) rather than per hour: its line carries units and no minutes.</summary>
    public static bool IsUnitBased(RateTypeConstants type)
        => type is RateTypeConstants.FlatShift or RateTypeConstants.FlatDay || IsStipend(type);

    /// <summary>Allowances are not wages for tax purposes, so payroll marks their lines (section 2a).</summary>
    public static bool IsNonTaxable(RateTypeConstants type) => IsStipend(type);

    /// <summary>The share of a whole week an assignment covers: its days inside the week divided by seven.</summary>
    private static decimal WeekFraction(PayInput input)
    {
        var first = input.AssignmentStart is { } start && start > input.WeekStart ? start : input.WeekStart;
        var weekEnd = input.WeekStart.PlusDays(6);
        var last = input.AssignmentEnd is { } end && end < weekEnd ? end : weekEnd;
        var days = Period.Between(first, last, PeriodUnits.Days).Days + 1;
        return Math.Clamp(days, 0, 7) / 7m;
    }

    /// <summary>
    /// The regular-class minutes of a week under its rule: what counts toward a 14-day period's threshold. The 8/80 service calls it for the first week of
    /// a period to learn how many regular hours the second week starts with.
    /// </summary>
    public static int RegularClassMinutes(PayInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var regular = input.Shifts
            .OrderBy(x => x.Start).ThenBy(x => x.Id)
            .Select(x => new Worked(x, x.Start.InZone(input.Zone).Date, FacilityCalendar.PaidMinutes(x.Start, x.End, x.UnpaidBreakMinutes)))
            .Where(x => x.Shift.ShiftType == ShiftTypeConstants.Regular && x.PaidMinutes > 0)
            .ToList();

        return ClassifyWeek(input, regular).Sum(x => x.Segments.Where(s => s.Class == PayClass.Regular).Sum(s => s.Minutes));
    }

    /// <summary>
    /// Splits every regular shift of the week into overtime classes, in start order (docs/pay-rules.md section 3). Each paid minute is banded by the daily
    /// rules and the consecutive-hours rule first; a minute that is still regular then counts toward the weekly (and 14-day) threshold and becomes
    /// overtime once that is used up. Overtime and double time minutes never count toward it, and no minute is counted twice.
    /// </summary>
    private static List<(Worked Shift, List<(PayClass Class, int Minutes)> Segments)> ClassifyWeek(PayInput input, List<Worked> regular)
    {
        var definition = OvertimeRules.For(input.Rule);
        var seventhDay = SeventhDayDate(input, definition, regular);
        var dayMinutes = new Dictionary<LocalDate, int>();
        var regularInWeek = 0;
        var runMinutes = 0;
        Instant? runEnd = null;
        var result = new List<(Worked, List<(PayClass, int)>)>();

        foreach (var shift in regular)
        {
            // Nevada: the daily rule applies only while the regular pay rate is under 1.5 x the minimum wage in force.
            var dailyApplies = DailyRuleApplies(input, definition, shift.Date);
            var dailyOt = dailyApplies ? definition.DailyOtAfterMinutes : null;
            var dailyDt = dailyApplies ? definition.DailyDtAfterMinutes : null;

            // On the seventh consecutive day the bands shift down: the first daily-overtime hours are overtime, then double time.
            var seventh = dailyApplies && seventhDay == shift.Date && dailyOt is not null;
            var overtimeFrom = seventh ? 0 : dailyOt ?? int.MaxValue;
            var doubleFrom = seventh ? dailyOt!.Value : dailyDt ?? int.MaxValue;

            // Back-to-back shifts are one run; any gap ends it.
            if (runEnd is null || shift.Shift.Start > runEnd)
                runMinutes = 0;

            dayMinutes.TryGetValue(shift.Date, out var before);

            var segments = new List<(PayClass Class, int Minutes)>();
            for (var m = 0; m < shift.PaidMinutes; m++)
            {
                var dayIndex = before + m;
                var payClass = dayIndex >= doubleFrom ? PayClass.DoubleTime : dayIndex >= overtimeFrom ? PayClass.Overtime : PayClass.Regular;

                if (payClass == PayClass.Regular && definition.ConsecutiveOtAfterMinutes is { } run && runMinutes + m >= run)
                    payClass = PayClass.Overtime;

                if (payClass == PayClass.Regular)
                {
                    var weekFull = definition.WeeklyOtAfterMinutes is { } week && regularInWeek >= week;
                    var periodFull = definition.Period == OvertimePeriod.FourteenDays
                        && definition.PeriodOtAfterMinutes is { } period
                        && input.PriorPeriodRegularMinutes + regularInWeek >= period;

                    if (weekFull || periodFull)
                        payClass = PayClass.Overtime;
                    else
                        regularInWeek++;
                }

                if (segments.Count > 0 && segments[^1].Class == payClass)
                    segments[^1] = (payClass, segments[^1].Minutes + 1);
                else
                    segments.Add((payClass, 1));
            }

            dayMinutes[shift.Date] = before + shift.PaidMinutes;
            runMinutes += shift.PaidMinutes;
            runEnd = runEnd is null || shift.Shift.End > runEnd ? shift.Shift.End : runEnd;
            result.Add((shift, segments));
        }

        return result;
    }

    /// <summary>Whether the daily rules apply on a date: always, except for a rule that stops them above a wage (Nevada).</summary>
    private static bool DailyRuleApplies(PayInput input, OvertimeRuleDefinition definition, LocalDate date)
    {
        if (definition.DailyOnlyBelowWageMultiple is not { } multiple)
            return true;

        var wage = input.MinimumWage ?? throw new InvalidOperationException($"The {input.Rule} rule needs the minimum wage setting in force.");
        return Lookup(input, RateTypeConstants.Regular, date).PayRate < multiple * wage;
    }

    /// <summary>
    /// The last date of the week, if the rule has a seventh-day band and every one of the seven dates has regular time (section 3).
    /// </summary>
    private static LocalDate? SeventhDayDate(PayInput input, OvertimeRuleDefinition definition, List<Worked> regular)
    {
        if (!definition.SeventhDay)
            return null;

        var dates = regular.Select(x => x.Date).ToHashSet();
        for (var i = 0; i < FacilityCalendar.DaysInWeek; i++)
        {
            if (!dates.Contains(input.WeekStart.PlusDays(i)))
                return null;
        }

        return FacilityCalendar.WeekEndOf(input.WeekStart);
    }

    /// <summary>
    /// The rate type and the pay and bill rates for one class of minutes on one date, after the holiday rule:
    /// a holiday-eligible minute is paid at the higher of its class rate and the holiday rate, pay and bill
    /// compared separately (section 4).
    /// </summary>
    private static (RateTypeConstants Type, decimal Pay, decimal Bill) PriceClass(PayInput input, LocalDate date, PayClass payClass, bool holidayEligible)
    {
        var (type, pay, bill) = ClassRate(input, date, payClass);

        if (holidayEligible && Find(input, RateTypeConstants.Holiday, date) is { } holiday)
        {
            var holidayWon = holiday.PayRate > pay || holiday.BillRate > bill;
            pay = Math.Max(pay, holiday.PayRate);
            bill = Math.Max(bill, holiday.BillRate);
            if (holidayWon)
                type = RateTypeConstants.Holiday;
        }

        return (type, pay, bill);
    }

    private static (RateTypeConstants Type, decimal Pay, decimal Bill) ClassRate(PayInput input, LocalDate date, PayClass payClass)
    {
        var regular = Lookup(input, RateTypeConstants.Regular, date);

        switch (payClass)
        {
            case PayClass.Overtime:
                return Find(input, RateTypeConstants.Overtime, date) is { } overtime
                    ? (RateTypeConstants.Overtime, overtime.PayRate, overtime.BillRate)
                    : (RateTypeConstants.Overtime, MoneyRounding.Round(regular.PayRate * OvertimeMultiplier), MoneyRounding.Round(regular.BillRate * OvertimeMultiplier));

            case PayClass.DoubleTime:
                return Find(input, RateTypeConstants.DoubleTime, date) is { } doubleTime
                    ? (RateTypeConstants.DoubleTime, doubleTime.PayRate, doubleTime.BillRate)
                    : (RateTypeConstants.DoubleTime, MoneyRounding.Round(regular.PayRate * DoubleTimeMultiplier), MoneyRounding.Round(regular.BillRate * DoubleTimeMultiplier));

            default:
                return (RateTypeConstants.Regular, regular.PayRate, regular.BillRate);
        }
    }

    /// <summary>The line of the given type in force on <paramref name="date"/>, or null.</summary>
    private static PayRateLine? Find(PayInput input, RateTypeConstants type, LocalDate date)
        => input.Rates
            .Where(x => x.RateType == type && x.EffectiveFrom <= date && (x.EffectiveTo is null || date <= x.EffectiveTo))
            .OrderByDescending(x => x.EffectiveFrom)
            .FirstOrDefault();

    private static PayRateLine Lookup(PayInput input, RateTypeConstants type, LocalDate date)
        => Find(input, type, date) ?? throw new MissingRateException(type, date);
}
