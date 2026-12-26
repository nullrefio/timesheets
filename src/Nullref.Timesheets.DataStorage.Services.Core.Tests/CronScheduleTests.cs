using Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

namespace Nullref.Timesheets.DataStorage.Services.Core.Tests;

/// <summary>Six-field expressions (seconds first); day-of-week is 0-6 with 0 = Sunday. 2026-10-14 is a Wednesday.</summary>
public class CronScheduleTests
{
    [Theory]
    [InlineData("0 0 8 * * *", "2026-10-14T08:00:00", true)]
    [InlineData("0 0 8 * * *", "2026-10-14T08:01:00", false)]
    [InlineData("0 */15 * * * *", "2026-10-14T09:45:00", true)]
    [InlineData("0 */15 * * * *", "2026-10-14T09:46:00", false)]
    [InlineData("0 30 6 * * 1-5", "2026-10-14T06:30:00", true)]
    [InlineData("0 30 6 * * 1-5", "2026-10-17T06:30:00", false)]   // Saturday
    [InlineData("0 30 6 * * 1-5", "2026-10-18T06:30:00", false)]   // Sunday is 0
    [InlineData("0 0 0 1 * *", "2026-11-01T00:00:00", true)]
    [InlineData("0 0 0 1 * *", "2026-11-02T00:00:00", false)]
    [InlineData("0 0 9 * * 1,3,5", "2026-10-14T09:00:00", true)]
    [InlineData("0 0 9 * * 1,3,5", "2026-10-15T09:00:00", false)]
    [InlineData("0 0-30/10 * * * *", "2026-10-14T09:20:00", true)]
    [InlineData("0 0-30/10 * * * *", "2026-10-14T09:40:00", false)]
    [InlineData("* 0 8 * * *", "2026-10-14T08:00:00", true)]
    public void IsDue_MatchesTheMinute(string expression, string utc, bool expected)
        => Assert.Equal(expected, CronSchedule.Parse(expression).IsDue(DateTime.SpecifyKind(DateTime.Parse(utc), DateTimeKind.Utc)));

    [Theory]
    [InlineData("0 0 9 15 * 1", "2026-10-15T09:00:00", true)]    // the 15th, a Thursday: day-of-month matches
    [InlineData("0 0 9 15 * 1", "2026-10-12T09:00:00", true)]    // a Monday: day-of-week matches
    [InlineData("0 0 9 15 * 1", "2026-10-14T09:00:00", false)]   // neither
    public void IsDue_WhenBothDayFieldsAreRestricted_EitherMayMatch(string expression, string utc, bool expected)
        => Assert.Equal(expected, CronSchedule.Parse(expression).IsDue(DateTime.SpecifyKind(DateTime.Parse(utc), DateTimeKind.Utc)));

    [Theory]
    [InlineData("")]
    [InlineData("0 0 8 * *")]            // five fields
    [InlineData("0 61 * * * *")]
    [InlineData("0 0 24 * * *")]
    [InlineData("0 0 8 * * 7")]
    [InlineData("0 */0 * * * *")]
    [InlineData("30 0 8 * * *")]         // the host ticks once a minute: seconds must be 0 or *
    [InlineData("a b c d e f")]
    [InlineData("0 0 8 * * * *")]
    public void Parse_RejectsMalformedExpressions(string expression)
        => Assert.ThrowsAny<Exception>(() => CronSchedule.Parse(expression));
}
