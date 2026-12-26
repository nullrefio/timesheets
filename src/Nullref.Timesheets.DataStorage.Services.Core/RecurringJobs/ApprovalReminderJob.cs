using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// Chases timesheets that are waiting for a decision (PLAN.md step 7 and step 39): after <see cref="ApprovalLinkSettings.ReminderAfterDays"/> days
/// the primary approvers are reminded daily, after <see cref="ApprovalLinkSettings.BackupAfterDays"/> the backup approvers are asked too, and after
/// <see cref="ApprovalLinkSettings.EscalateAfterDays"/> the account managers are told once.
/// </summary>
/// <remarks>
/// A reminder carries a fresh link, because only the hash of an earlier token is kept. To stay at one
/// reminder per day however often the job runs, a timesheet that already had a link issued in the last
/// 24 hours (its newest link still has more than <c>ExpirationDays - 1</c> days to live) is skipped.
/// The data model has no link from a facility to one account manager, so every active account manager gets the alert.
/// </remarks>
[ScopedLifetime]
public class ApprovalReminderJob : RecurringJobBase
{
    private const string RelatedType = "Timesheet";

    private readonly IApprovalRequester _approvalRequester;
    private readonly INotificationService _notifications;
    private readonly ApprovalLinkSettings _settings;

    public ApprovalReminderJob(
        IServiceConfiguration serviceConfiguration, IApprovalRequester approvalRequester, INotificationService notifications, ApprovalLinkSettings settings)
        : base(serviceConfiguration)
    {
        _approvalRequester = approvalRequester.ThrowIfArgumentNull();
        _notifications = notifications.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    // Every day at 14:00 UTC (morning in the US Central time zone).
    public override string CronExpression => "0 0 14 * * *";

    public override async Task Process()
    {
        var now = _dateService.CurrentDate;
        var waitingSince = now.AddDays(-_settings.ReminderAfterDays);
        var recentLinkCutoff = now.AddDays(_settings.ExpirationDays - 1);

        var due = await _context.Timesheet
            .AsNoTracking()
            .Where(x => x.Status == TimesheetStatusConstants.Submitted && x.SubmittedTimestamp < waitingSince)
            .Where(x => !x.ApprovalLinkList.Any(l => l.ExpiresTimestamp > recentLinkCutoff))
            .Select(x => x.Id)
            .ToListAsync();

        foreach (var timesheetId in due)
            await _approvalRequester.RequestApproval(timesheetId, true);

        var escalated = await Escalate();

        _logger.LogInformation("Approval reminders sent for {Count} timesheets; {Escalated} escalated to account managers.", due.Count, escalated);
    }

    /// <summary>Alerts every active account manager, once per timesheet, about each submitted timesheet older than the escalation threshold. Returns how many timesheets.</summary>
    public async Task<int> Escalate()
    {
        var cutoff = _dateService.CurrentDate.AddDays(-_settings.EscalateAfterDays);
        var stuck = await _context.Timesheet
            .AsNoTracking()
            .Where(x => x.Status == TimesheetStatusConstants.Submitted && x.SubmittedTimestamp < cutoff)
            .Select(x => new
            {
                x.Id,
                x.WeekStart,
                x.SubmittedTimestamp,
                Facility = x.Assignment.Facility.Name,
                x.Assignment.Clinician.FirstName,
                x.Assignment.Clinician.LastName,
            })
            .ToListAsync();

        if (stuck.Count == 0)
            return 0;

        var stuckIds = stuck.Select(x => x.Id).ToList();
        var alreadyAlerted = await _context.NotificationMessage
            .AsNoTracking()
            .Where(x => x.Kind == NotificationKindConstants.ApprovalEscalated && x.RelatedEntityType == RelatedType && stuckIds.Contains(x.RelatedEntityId!.Value))
            .Select(x => x.RelatedEntityId!.Value)
            .Distinct()
            .ToListAsync();

        var managers = await _context.AppUser
            .AsNoTracking()
            .Where(x => x.IsActive && x.Role == UserRoleConstants.AccountManager)
            .Select(x => new { x.Id, x.Email, x.DisplayName })
            .ToListAsync();

        var count = 0;
        foreach (var item in stuck.Where(x => !alreadyAlerted.Contains(x.Id)))
        {
            var entries = await _context.ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == item.Id).ToListAsync();
            var url = $"{_settings.WebsiteBaseUrl.TrimEnd('/')}/timesheets/{item.Id}";
            var days = (int)Math.Floor((_dateService.CurrentDate - item.SubmittedTimestamp!.Value).TotalDays);

            foreach (var manager in managers)
            {
                await _notifications.Send(new NotificationRequest
                {
                    Kind = NotificationKindConstants.ApprovalEscalated,
                    RecipientUserId = manager.Id,
                    Email = manager.Email,
                    Name = manager.DisplayName,
                    RelatedEntityType = RelatedType,
                    RelatedEntityId = item.Id,
                    Data = new NotificationData()
                        .With("clinician", $"{item.FirstName} {item.LastName}")
                        .With("week", NotificationFormat.Week(item.WeekStart))
                        .With("facility", item.Facility)
                        .With("hours", NotificationFormat.Hours(entries))
                        .With("waitingDays", days.ToString(System.Globalization.CultureInfo.InvariantCulture))
                        .With("url", url)
                        .With("shortUrl", url),
                });
            }

            count++;
        }

        return count;
    }
}
