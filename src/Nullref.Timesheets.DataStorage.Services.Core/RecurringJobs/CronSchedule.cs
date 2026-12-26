namespace Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// A minimal reader for the six-field cron expressions (seconds first) that <see cref="RecurringJobBase"/> declares.
/// Supports <c>*</c>, numbers, lists (<c>1,15</c>), ranges (<c>1-5</c>) and steps (<c>*/10</c>, <c>0-30/5</c>) in every
/// field; day-of-week is 0-6 with 0 = Sunday. No names, no <c>?</c>/<c>L</c>/<c>W</c>. The hosted service ticks once a
/// minute, so the seconds field must be <c>0</c> or <c>*</c> and a due check is made per whole minute (UTC).
/// </summary>
public sealed class CronSchedule
{
    private readonly HashSet<int> _minutes;
    private readonly HashSet<int> _hours;
    private readonly HashSet<int> _daysOfMonth;
    private readonly HashSet<int> _months;
    private readonly HashSet<int> _daysOfWeek;
    private readonly bool _domAny;
    private readonly bool _dowAny;

    private CronSchedule(HashSet<int> minutes, HashSet<int> hours, HashSet<int> daysOfMonth, HashSet<int> months, HashSet<int> daysOfWeek, bool domAny, bool dowAny)
    {
        _minutes = minutes;
        _hours = hours;
        _daysOfMonth = daysOfMonth;
        _months = months;
        _daysOfWeek = daysOfWeek;
        _domAny = domAny;
        _dowAny = dowAny;
    }

    public static CronSchedule Parse(string expression)
    {
        var fields = (expression ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 6)
            throw new FormatException($"Cron expression '{expression}' must have six fields (seconds minutes hours day-of-month month day-of-week).");

        var seconds = Field(fields[0], 0, 59);
        if (!seconds.SetEquals([0]) && fields[0] != "*")
            throw new FormatException($"Cron expression '{expression}': the hosted scheduler runs once a minute, so seconds must be 0 or *.");

        return new CronSchedule(
            Field(fields[1], 0, 59),
            Field(fields[2], 0, 23),
            Field(fields[3], 1, 31),
            Field(fields[4], 1, 12),
            Field(fields[5], 0, 6),
            domAny: fields[3] == "*",
            dowAny: fields[5] == "*");
    }

    /// <summary>True when the minute containing <paramref name="utc"/> matches the schedule.</summary>
    public bool IsDue(DateTime utc)
    {
        if (!_minutes.Contains(utc.Minute) || !_hours.Contains(utc.Hour) || !_months.Contains(utc.Month))
            return false;

        var domMatch = _daysOfMonth.Contains(utc.Day);
        var dowMatch = _daysOfWeek.Contains((int)utc.DayOfWeek);

        // Standard cron: when both day fields are restricted, either may match; when one is *, the other decides.
        if (_domAny && _dowAny) return true;
        if (_domAny) return dowMatch;
        if (_dowAny) return domMatch;
        return domMatch || dowMatch;
    }

    private static HashSet<int> Field(string text, int min, int max)
    {
        var result = new HashSet<int>();

        foreach (var part in text.Split(','))
        {
            var step = 1;
            var range = part;
            var slash = part.IndexOf('/');
            if (slash >= 0)
            {
                step = int.Parse(part[(slash + 1)..], System.Globalization.CultureInfo.InvariantCulture);
                range = part[..slash];
                if (step <= 0)
                    throw new FormatException($"Cron step in '{text}' must be positive.");
            }

            int from, to;
            if (range == "*")
            {
                from = min;
                to = max;
            }
            else if (range.Contains('-'))
            {
                var bounds = range.Split('-');
                from = int.Parse(bounds[0], System.Globalization.CultureInfo.InvariantCulture);
                to = int.Parse(bounds[1], System.Globalization.CultureInfo.InvariantCulture);
            }
            else
            {
                from = int.Parse(range, System.Globalization.CultureInfo.InvariantCulture);
                to = slash >= 0 ? max : from;
            }

            if (from < min || to > max || from > to)
                throw new FormatException($"Cron field '{text}' is outside {min}-{max}.");

            for (var value = from; value <= to; value += step)
                result.Add(value);
        }

        return result;
    }
}
