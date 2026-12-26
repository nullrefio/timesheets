using System.Globalization;
using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;

namespace Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// Two reminders for people who use the time clock (PLAN.md step 34). Both go out as the <c>ClockInReminder</c> kind, which is a text by default and only to
/// someone who has a phone number and agreed to texts, so a clinician who never opted in is never texted.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Still clocked in: a session open for more than <see cref="ClockRules.ForgottenClockOutHours"/> hours.</item>
/// <item>No punch: a shift row on a draft week, for an assignment that uses shift templates, that began <see cref="ClockRules.MissedClockInMinutes"/> minutes ago with no clock-in since two hours before it.</item>
/// </list>
/// Each reminder is sent once: the message row names what it was about, and a thing that already has one is skipped.
/// </remarks>
[ScopedLifetime]
public class ClockReminderJob : RecurringJobBase
{
    private const string StillClockedInType = "ClockPunch";
    private const string MissedClockInType = "ShiftEntry";

    /// <summary>Sessions older than this are abandoned, not forgotten; they are left to the clinician to discard.</summary>
    private const int ForgottenCeilingHours = 72;

    private readonly INotificationService _notifications;
    private readonly ApprovalLinkSettings _settings;

    public ClockReminderJob(IServiceConfiguration serviceConfiguration, INotificationService notifications, ApprovalLinkSettings settings)
        : base(serviceConfiguration)
    {
        _notifications = notifications.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    // Every 15 minutes.
    public override string CronExpression => "0 */15 * * * *";

    public override async Task Process()
    {
        var stillIn = await RemindStillClockedIn();
        var missed = await RemindMissedClockIn();
        _logger.LogInformation("Clock reminders: {StillIn} still clocked in, {Missed} missed clock-ins.", stillIn, missed);
    }

    private async Task<int> RemindStillClockedIn()
    {
        var now = _dateService.CurrentDate;
        var tooLong = now.AddHours(-ClockRules.ForgottenClockOutHours);
        var ceiling = now.AddHours(-ForgottenCeilingHours);

        var open = await _context.ClockPunch
            .AsNoTracking()
            .Where(p => p.Kind == ClockPunchKindConstants.ClockIn && p.PunchTimestamp < tooLong && p.PunchTimestamp > ceiling)
            .Where(p => !_context.ClockPunch.Any(o => o.Kind == ClockPunchKindConstants.ClockOut
                && o.Assignment.ClinicianId == p.Assignment.ClinicianId && o.PunchTimestamp >= p.PunchTimestamp))
            .Select(p => new
            {
                p.Id,
                p.PunchTimestamp,
                UserId = (Guid?)p.Assignment.Clinician.AppUserId,
                Name = p.Assignment.Clinician.FirstName,
                Facility = p.Assignment.Facility.Name,
                Zone = p.Assignment.Facility.TimeZoneId,
            })
            .ToListAsync();

        var sent = 0;
        foreach (var item in open)
        {
            if (item.UserId is null || await AlreadySent(StillClockedInType, item.Id))
                continue;

            var since = FormatLocal(item.PunchTimestamp, item.Zone);
            await Send(item.UserId.Value, item.Name, StillClockedInType, item.Id,
                "You are still clocked in",
                $"You clocked in at {item.Facility} at {since} and have not clocked out.");
            sent++;
        }

        return sent;
    }

    private async Task<int> RemindMissedClockIn()
    {
        var now = _dateService.CurrentDate;
        var latest = now.AddMinutes(-ClockRules.MissedClockInMinutes);
        var earliest = now.AddMinutes(-(ClockRules.MissedClockInMinutes + 30));

        var due = await _context.ShiftEntry
            .AsNoTracking()
            .Where(e => e.AdjustsEntryId == null && !e.IsVoid && e.StartTimestamp <= latest && e.StartTimestamp >= earliest)
            .Where(e => e.Timesheet.Status == TimesheetStatusConstants.Draft && e.Timesheet.Assignment.ShiftTemplateList.Any())
            .Where(e => !_context.ClockPunch.Any(p => p.AssignmentId == e.Timesheet.AssignmentId
                && p.Kind == ClockPunchKindConstants.ClockIn && p.PunchTimestamp >= e.StartTimestamp.AddHours(-2)))
            .Select(e => new
            {
                e.Id,
                e.StartTimestamp,
                UserId = (Guid?)e.Timesheet.Assignment.Clinician.AppUserId,
                Name = e.Timesheet.Assignment.Clinician.FirstName,
                Facility = e.Timesheet.Assignment.Facility.Name,
                Zone = e.Timesheet.Assignment.Facility.TimeZoneId,
            })
            .ToListAsync();

        var sent = 0;
        foreach (var item in due)
        {
            if (item.UserId is null || await AlreadySent(MissedClockInType, item.Id))
                continue;

            var at = FormatLocal(item.StartTimestamp, item.Zone);
            await Send(item.UserId.Value, item.Name, MissedClockInType, item.Id,
                "Time to clock in",
                $"Your shift at {item.Facility} was due to start at {at}. You have not clocked in yet.");
            sent++;
        }

        return sent;
    }

    private Task<bool> AlreadySent(string relatedType, Guid relatedId)
        => _context.NotificationMessage.AnyAsync(x => x.Kind == NotificationKindConstants.ClockInReminder && x.RelatedEntityType == relatedType && x.RelatedEntityId == relatedId);

    private async Task Send(Guid userId, string name, string relatedType, Guid relatedId, string subject, string message)
    {
        var url = $"{_settings.WebsiteBaseUrl.TrimEnd('/')}/week";
        await _notifications.Send(new NotificationRequest
        {
            Kind = NotificationKindConstants.ClockInReminder,
            RecipientUserId = userId,
            Name = name,
            RelatedEntityType = relatedType,
            RelatedEntityId = relatedId,
            Data = new NotificationData().With("subject", subject).With("message", message).With("url", url).With("shortUrl", url),
        });
    }

    private static string FormatLocal(DateTime utc, string zoneId)
    {
        var zone = DateTimeZoneProviders.Tzdb[zoneId];
        var local = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(utc), zone);
        return local.ToString("h:mm tt", CultureInfo.InvariantCulture);
    }
}
