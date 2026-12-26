using System.Globalization;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

/// <summary>How dates, hours and money read in a message, and the values every timesheet message needs.</summary>
public static class NotificationFormat
{
    /// <summary><c>Oct 19-25</c>, or <c>Oct 28-Nov 3</c> when the week crosses a month.</summary>
    public static string Week(DateOnly start)
    {
        var end = start.AddDays(6);
        var first = start.ToString("MMM d", CultureInfo.InvariantCulture);
        return start.Month == end.Month
            ? $"{first}-{end.Day.ToString(CultureInfo.InvariantCulture)}"
            : $"{first}-{end.ToString("MMM d", CultureInfo.InvariantCulture)}";
    }

    /// <summary><c>9:14 AM UTC</c></summary>
    public static string Time(DateTime utc) => utc.ToString("h:mm tt", CultureInfo.InvariantCulture) + " UTC";

    public static string Date(DateOnly value) => value.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    public static string Money(decimal value) => value.ToString("C2", CultureInfo.GetCultureInfo("en-US"));

    /// <summary>The paid hours of the entries that count, to one decimal place.</summary>
    public static string Hours(IEnumerable<DbEntity.ShiftEntry> entries)
    {
        var minutes = entries.Effective().Sum(x => Math.Max(0, (x.EndTimestamp - x.StartTimestamp).TotalMinutes - x.UnpaidBreakMinutes));
        return (minutes / 60d).ToString("0.0", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The origin short links use: the short-link base if set, otherwise the website base. <paramref name="prefix"/> says what the code opens:
    /// <c>a</c> an approval, <c>i</c> an invitation, <c>r</c> a password reset, <c>s</c> a sign-in link.
    /// </summary>
    public static string ShortLink(ApprovalLinkSettings settings, string code, string prefix = "a")
    {
        var origin = string.IsNullOrWhiteSpace(settings.ShortLinkBaseUrl) ? settings.WebsiteBaseUrl : settings.ShortLinkBaseUrl;
        return $"{origin.TrimEnd('/')}/{prefix}/{code}";
    }
}
