using NodaTime;

namespace Nullref.Timesheets.Infrastructure.PayEngine;

/// <summary>The presets, as <see cref="OvertimeRuleDefinition"/>s, and the text and worked examples that are built from them.</summary>
public static class OvertimeRules
{
    private const int Hour = 60;

    /// <summary>Nevada's daily rule applies below this multiple of the state minimum wage (NRS 608.018).</summary>
    public const decimal NevadaWageMultiple = 1.5m;

    /// <summary>The presets a user can choose, in the order they are shown.</summary>
    public static IReadOnlyList<OvertimeRuleConstants> Presets { get; } =
    [
        OvertimeRuleConstants.None,
        OvertimeRuleConstants.Weekly40,
        OvertimeRuleConstants.CaliforniaDaily,
        OvertimeRuleConstants.AlaskaDaily,
        OvertimeRuleConstants.ColoradoDaily,
        OvertimeRuleConstants.NevadaDaily,
        OvertimeRuleConstants.EightEighty,
    ];

    public static OvertimeRuleDefinition For(OvertimeRuleConstants rule) => rule switch
    {
        OvertimeRuleConstants.None => new OvertimeRuleDefinition(),
        OvertimeRuleConstants.Weekly40 => new OvertimeRuleDefinition(WeeklyOtAfterMinutes: 40 * Hour),
        OvertimeRuleConstants.CaliforniaDaily => new OvertimeRuleDefinition(
            DailyOtAfterMinutes: 8 * Hour, DailyDtAfterMinutes: 12 * Hour, WeeklyOtAfterMinutes: 40 * Hour, SeventhDay: true),
        OvertimeRuleConstants.AlaskaDaily => new OvertimeRuleDefinition(DailyOtAfterMinutes: 8 * Hour, WeeklyOtAfterMinutes: 40 * Hour),
        OvertimeRuleConstants.ColoradoDaily => new OvertimeRuleDefinition(
            DailyOtAfterMinutes: 12 * Hour, WeeklyOtAfterMinutes: 40 * Hour, ConsecutiveOtAfterMinutes: 12 * Hour),
        OvertimeRuleConstants.NevadaDaily => new OvertimeRuleDefinition(
            DailyOtAfterMinutes: 8 * Hour, WeeklyOtAfterMinutes: 40 * Hour, DailyOnlyBelowWageMultiple: NevadaWageMultiple),
        OvertimeRuleConstants.EightEighty => new OvertimeRuleDefinition(
            DailyOtAfterMinutes: 8 * Hour, Period: OvertimePeriod.FourteenDays, PeriodOtAfterMinutes: 80 * Hour),
        _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "Not an overtime rule."),
    };

    /// <summary>The short name shown for a rule.</summary>
    public static string NameOf(OvertimeRuleConstants rule) => rule switch
    {
        OvertimeRuleConstants.None => "No overtime",
        OvertimeRuleConstants.Weekly40 => "Weekly 40",
        OvertimeRuleConstants.CaliforniaDaily => "California daily",
        OvertimeRuleConstants.AlaskaDaily => "Alaska daily",
        OvertimeRuleConstants.ColoradoDaily => "Colorado daily",
        OvertimeRuleConstants.NevadaDaily => "Nevada daily",
        OvertimeRuleConstants.EightEighty => "Hospital 8/80",
        _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "Not an overtime rule."),
    };

    /// <summary>True when the rule counts regular hours over a 14-day period and so needs the assignment's period start date.</summary>
    public static bool NeedsPeriodAnchor(OvertimeRuleConstants rule) => rule != OvertimeRuleConstants.Unknown && For(rule).Period == OvertimePeriod.FourteenDays;

    /// <summary>True when the rule depends on a dated minimum-wage setting.</summary>
    public static bool NeedsMinimumWage(OvertimeRuleConstants rule) => rule != OvertimeRuleConstants.Unknown && For(rule).DailyOnlyBelowWageMultiple is not null;

    /// <summary>The thresholds in words, one line each, written from the definition (so the page cannot drift from the engine).</summary>
    public static IReadOnlyList<string> Describe(OvertimeRuleConstants rule)
    {
        var d = For(rule);
        var lines = new List<string>();

        if (d.DailyOtAfterMinutes is { } dailyOt)
        {
            lines.Add(d.DailyDtAfterMinutes is { } dt
                ? $"Hours {Hours(dailyOt)} to {Hours(dt)} in a day are overtime; hours past {Hours(dt)} are double time."
                : $"Hours past {Hours(dailyOt)} in a day are overtime.");
        }

        if (d.SeventhDay && d.DailyOtAfterMinutes is { } seventh)
            lines.Add($"On the seventh consecutive day worked in the week, the first {Hours(seventh)} hours are overtime and the rest double time.");

        if (d.ConsecutiveOtAfterMinutes is { } run)
            lines.Add($"Hours past {Hours(run)} of unbroken work (shifts that start the moment the last one ends) are overtime, whatever the day.");

        if (d.WeeklyOtAfterMinutes is { } week)
            lines.Add($"Hours past {Hours(week)} regular hours in the week are overtime. Hours already paid as daily overtime or double time do not count toward the {Hours(week)}.");

        if (d.Period == OvertimePeriod.FourteenDays && d.PeriodOtAfterMinutes is { } period)
            lines.Add($"Hours past {Hours(period)} regular hours in the {OvertimeRuleDefinition.PeriodDays}-day period are overtime, counted across the two weeks of the period. Hours already paid as daily overtime do not count toward the {Hours(period)}.");

        if (d.DailyOnlyBelowWageMultiple is { } multiple)
            lines.Add($"The daily rule applies only while the regular pay rate is under {multiple:0.0} times the Nevada minimum wage; at or above that rate only the weekly rule applies.");

        if (lines.Count == 0)
            lines.Add("No overtime: every regular hour is paid at the regular rate.");

        return lines;
    }

    private static string Hours(int minutes) => (minutes / (double)Hour).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>One shift of a worked example: a weekday (0 = Monday) and the hour it starts, and its length.</summary>
    public sealed record ExampleShift(int Day, int StartHour, int Hours);

    /// <summary>A worked example, and what the engine itself makes of it.</summary>
    public sealed record Example(
        string Description,
        IReadOnlyList<ExampleShift> Shifts,
        decimal RegularPayRate,
        int PriorPeriodRegularMinutes,
        IReadOnlyList<(RateTypeConstants RateType, int Minutes)> Result);

    private static readonly DateTimeZone ExampleZone = DateTimeZoneProviders.Tzdb["America/Chicago"];
    private static readonly LocalDate ExampleMonday = new(2026, 10, 5);

    /// <summary>The worked example for a rule: shifts chosen to show its thresholds, with the engine's own classification of them.</summary>
    public static Example ExampleFor(OvertimeRuleConstants rule)
    {
        var (description, shifts, wage, prior) = rule switch
        {
            OvertimeRuleConstants.None => ("Five 10-hour days.", Days(10, 10, 10, 10, 10), 50m, 0),
            OvertimeRuleConstants.Weekly40 => ("Five 10-hour days.", Days(10, 10, 10, 10, 10), 50m, 0),
            OvertimeRuleConstants.CaliforniaDaily => ("Monday 14 hours, Tuesday to Thursday 10 hours, Friday and Saturday 8 hours.", Days(14, 10, 10, 10, 8, 8), 50m, 0),
            OvertimeRuleConstants.AlaskaDaily => ("Monday to Thursday 10 hours, Friday and Saturday 8 hours.", Days(10, 10, 10, 10, 8, 8), 50m, 0),
            OvertimeRuleConstants.ColoradoDaily => ("A 12-hour night shift on Monday from 7 pm, then 8 hours on Tuesday from 7 am, straight after it.",
                new List<ExampleShift> { new(0, 19, 12), new(1, 7, 8) }, 50m, 0),
            OvertimeRuleConstants.NevadaDaily => ("Four 10-hour days, paid $15.00 an hour (under 1.5 times the minimum wage).", Days(10, 10, 10, 10), 15m, 0),
            OvertimeRuleConstants.EightEighty => ("The second week of a 14-day period, after a first week with 48 regular hours: six 10-hour days.", Days(10, 10, 10, 10, 10, 10), 50m, 48 * Hour),
            _ => throw new ArgumentOutOfRangeException(nameof(rule), rule, "Not an overtime rule."),
        };

        var result = PayCalculator.Calculate(ExampleInput(rule, shifts, wage, prior));
        return new Example(description, shifts, wage, prior, result.Lines.Select(l => (l.RateType, l.Minutes)).ToList());
    }

    private static List<ExampleShift> Days(params int[] hours) => hours.Select((h, i) => new ExampleShift(i, 7, h)).ToList();

    /// <summary>The engine input for an example: a one-rate card (regular only; overtime and double time at 1.5 and 2.0 times), in a Chicago week starting Monday 2026-10-05.</summary>
    private static PayInput ExampleInput(OvertimeRuleConstants rule, IReadOnlyList<ExampleShift> shifts, decimal wage, int prior)
    {
        var payShifts = shifts.Select(s =>
        {
            var start = ExampleZone.AtStrictly(ExampleMonday.PlusDays(s.Day).At(new LocalTime(s.StartHour, 0))).ToInstant();
            return new PayShift(Guid.Empty, start, start.Plus(Duration.FromHours(s.Hours)), 0, ShiftTypeConstants.Regular);
        }).ToList();

        return new PayInput(
            ExampleZone, ExampleMonday, rule, payShifts,
            [new PayRateLine(RateTypeConstants.Regular, wage, wage, new LocalDate(2020, 1, 1), null)],
            new HashSet<LocalDate>(),
            MinimumWage: rule == OvertimeRuleConstants.NevadaDaily ? NevadaExampleMinimumWage : null,
            PriorPeriodRegularMinutes: prior);
    }

    /// <summary>The Nevada minimum wage the worked example assumes ($12.00 an hour, so the daily rule applies below $18.00).</summary>
    public const decimal NevadaExampleMinimumWage = 12.00m;
}
