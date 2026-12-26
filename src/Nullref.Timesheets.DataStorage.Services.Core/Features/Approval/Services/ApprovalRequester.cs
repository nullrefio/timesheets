using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;

/// <summary>
/// Asks the facility's approvers to decide a timesheet: one private link per active approver, sent through
/// <see cref="INotificationService"/>. Called after a submit or a correction request, and by the daily
/// reminder job.
/// </summary>
/// <remarks>
/// Internal to the service layer (no <c>[CommandMethod]</c>): it is not an API operation.
/// </remarks>
public interface IApprovalRequester
{
    Task RequestApproval(Guid timesheetId, bool reminder);
}

[ScopedLifetime]
public class ApprovalRequester : ServiceBase, IApprovalRequester
{
    private readonly INotificationService _notificationService;
    private readonly ApprovalLinkSettings _settings;

    public ApprovalRequester(IServiceConfiguration serviceConfiguration, INotificationService notificationService, ApprovalLinkSettings settings)
        : base(serviceConfiguration)
    {
        _notificationService = notificationService.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task RequestApproval(Guid timesheetId, bool reminder)
    {
        var timesheet = await _context.Timesheet
            .AsNoTracking()
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == timesheetId);

        if (timesheet is null)
            return;

        // Backups are asked once a timesheet has waited BackupAfterDays; until then the primary approvers, and whoever stands in for them today.
        var waitingDays = timesheet.SubmittedTimestamp is { } submitted ? (_dateService.CurrentDate - submitted).TotalDays : 0;
        var includeBackups = reminder && waitingDays >= _settings.BackupAfterDays;
        var approverIds = await ApproverScope.UsersFor(_context, timesheet.Assignment.FacilityId, DateOnly.FromDateTime(_dateService.CurrentDate), includeBackups);
        var approvers = await _context.AppUser
            .AsNoTracking()
            .Where(x => approverIds.Contains(x.Id))
            .Select(x => new { AppUserId = x.Id, x.Email, x.DisplayName })
            .ToListAsync();

        if (approvers.Count == 0)
        {
            _logger.LogWarning("No active approver for facility {FacilityId}; timesheet {TimesheetId} can only be decided in the app by staff.",
                timesheet.Assignment.FacilityId, timesheet.Id);
            return;
        }

        var now = _dateService.CurrentDate;
        var expires = now.AddDays(_settings.ExpirationDays);
        var isCorrection = timesheet.Status != TimesheetStatusConstants.Submitted;
        var kind = reminder
            ? NotificationKindConstants.ApprovalReminder
            : isCorrection ? NotificationKindConstants.CorrectionRequested : NotificationKindConstants.ApprovalRequested;
        var clinician = $"{timesheet.Assignment.Clinician.FirstName} {timesheet.Assignment.Clinician.LastName}";
        var entries = await _context.ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == timesheet.Id).ToListAsync();

        var requests = new List<NotificationRequest>();
        foreach (var approver in approvers)
        {
            // Only the hash is stored; the token exists only in the messages below. The short code stands for the same link, for a text.
            var token = SecureToken.Generate();
            var shortCode = SecureToken.GenerateShortCode();
            _context.ApprovalLink.Add(new DbEntity.ApprovalLink
            {
                TimesheetId = timesheet.Id,
                ApproverUserId = approver.AppUserId,
                TokenHash = SecureToken.Hash(token),
                ShortCode = shortCode,
                ExpiresTimestamp = expires,
            });

            requests.Add(new NotificationRequest
            {
                Kind = kind,
                RecipientUserId = approver.AppUserId,
                Email = approver.Email,
                Name = approver.DisplayName,
                RelatedEntityType = "Timesheet",
                RelatedEntityId = timesheet.Id,
                Data = new NotificationData()
                    .With("clinician", clinician)
                    .With("week", NotificationFormat.Week(timesheet.WeekStart))
                    .With("facility", timesheet.Assignment.Facility.Name)
                    .With("hours", NotificationFormat.Hours(entries))
                    .With("expiresDays", _settings.ExpirationDays.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    .With("url", $"{_settings.WebsiteBaseUrl.TrimEnd('/')}/approve/{token}")
                    .With("shortUrl", NotificationFormat.ShortLink(_settings, shortCode))
                    .With("replyHint", timesheet.Assignment.Facility.SmsReplyApproval && !isCorrection ? " Reply YES to approve." : string.Empty),
            });
        }

        await _context.SaveChangesAsync();

        foreach (var request in requests)
            await _notificationService.Send(request);
    }
}
