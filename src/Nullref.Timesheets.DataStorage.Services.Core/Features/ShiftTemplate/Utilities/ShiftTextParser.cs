using System.Text.RegularExpressions;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Utilities;

/// <summary>
/// Reads the shift description a placement arrives with ("7a-7p", "Days 7am-7pm", "Nights 19:00-07:30") into a
/// pattern. It reads only what is unambiguous: both times with am/pm, or 24-hour times. "7-7" is left alone.
/// </summary>
public static partial class ShiftTextParser
{
    public sealed record Parsed(string Name, int StartMinute, int DurationMinutes);

    [GeneratedRegex(@"(?<label>[A-Za-z][A-Za-z ]*?)?\s*(?<h1>\d{1,2})(?::?(?<m1>\d{2}))?\s*(?<p1>[ap]m?)?\s*(?:-|–|—|to)\s*(?<h2>\d{1,2})(?::?(?<m2>\d{2}))?\s*(?<p2>[ap]m?)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Pattern();

    public static Parsed? Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var match = Pattern().Match(text.Trim());
        if (!match.Success)
            return null;

        var start = ToMinute(match.Groups["h1"].Value, match.Groups["m1"].Value, match.Groups["p1"].Value);
        var end = ToMinute(match.Groups["h2"].Value, match.Groups["m2"].Value, match.Groups["p2"].Value);
        if (start is null || end is null)
            return null;

        var duration = ((end.Value - start.Value) % 1440 + 1440) % 1440;
        if (duration == 0)
            return null;

        var label = match.Groups["label"].Value.Trim();
        var name = (label.Length > 0 ? CapitalizeWord(label) : start.Value >= 15 * 60 || start.Value < 4 * 60 ? "Nights" : "Days")
            + " " + Format(start.Value) + "-" + Format(end.Value);
        return new Parsed(name.Length > DbEntity.ShiftTemplate.MaxLengthValues.Name ? name[..DbEntity.ShiftTemplate.MaxLengthValues.Name] : name, start.Value, duration);
    }

    /// <summary>"7a", "7:30p", "12a" for midnight: how a chip shows a time.</summary>
    public static string Format(int minuteOfDay)
    {
        var hour = minuteOfDay / 60 % 24;
        var minute = minuteOfDay % 60;
        var suffix = hour < 12 ? "a" : "p";
        var hour12 = hour % 12 == 0 ? 12 : hour % 12;
        return minute == 0 ? $"{hour12}{suffix}" : $"{hour12}:{minute:00}{suffix}";
    }

    private static string CapitalizeWord(string text)
        => char.ToUpperInvariant(text[0]) + text[1..].ToLowerInvariant();

    private static int? ToMinute(string hourText, string minuteText, string meridiem)
    {
        if (!int.TryParse(hourText, out var hour))
            return null;

        var minute = 0;
        if (minuteText.Length > 0 && !int.TryParse(minuteText, out minute))
            return null;
        if (minute is < 0 or > 59)
            return null;

        if (meridiem.Length > 0)
        {
            if (hour is < 1 or > 12)
                return null;
            var pm = char.ToLowerInvariant(meridiem[0]) == 'p';
            hour = hour % 12 + (pm ? 12 : 0);
            return hour * 60 + minute;
        }

        // No am/pm: only a 24-hour time is clear. "07:00", "0700", "19:30", "00:00".
        var twentyFourHour = hour > 12 || hour == 0 || minuteText.Length > 0;
        if (!twentyFourHour || hour > 23)
            return null;
        return hour * 60 + minute;
    }
}
