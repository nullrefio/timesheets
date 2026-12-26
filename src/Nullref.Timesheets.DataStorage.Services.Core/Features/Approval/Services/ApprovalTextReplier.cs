using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Services;
using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;

/// <summary>Approving by text: what an inbound "YES" does (PLAN.md step 39). Internal to the service layer; the Twilio webhook calls it after checking the signature.</summary>
public interface IApprovalTextReplier
{
    /// <summary>The reply to send back, or null for no reply at all (not a YES, or the number is not an approver who agreed to texts).</summary>
    Task<string?> Reply(string fromPhone, string body);
}

/// <summary>
/// A YES approves only when it cannot be about anything else: the number belongs to an active approver who agreed to texts, the facility has
/// switched text approval on, the facility does not ask approvers to type their name, and exactly one timesheet is waiting on them. With more than one
/// waiting nothing is approved and the reply says where to look. The decision is recorded like an emailed-link decision (the text is the private channel).
/// </summary>
[ScopedLifetime]
public class ApprovalTextReplier : ServiceBase, IApprovalTextReplier
{
    private readonly IPayCalculationService _payCalculationService;
    private readonly INotificationService _notificationService;
    private readonly ApprovalLinkSettings _settings;

    public ApprovalTextReplier(
        IServiceConfiguration serviceConfiguration, IPayCalculationService payCalculationService, INotificationService notificationService, ApprovalLinkSettings settings)
        : base(serviceConfiguration)
    {
        _payCalculationService = payCalculationService.ThrowIfArgumentNull();
        _notificationService = notificationService.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<string?> Reply(string fromPhone, string body)
    {
        if (!IsYes(body))
            return null;

        var phone = PhoneNumber.TryNormalize(fromPhone ?? string.Empty);
        if (phone is null)
            return null;

        var approver = await _context.AppUser.FirstOrDefaultAsync(x =>
            x.PhoneE164 == phone && x.IsActive && x.SmsOptInTimestamp != null && x.Role == UserRoleConstants.Approver);
        if (approver is null)
            return null;

        var now = _dateService.CurrentDate;
        var facilityIds = await ApproverScope.FacilitiesFor(_context, approver.Id, DateOnly.FromDateTime(now));
        var origin = _settings.WebsiteBaseUrl.TrimEnd('/');
        var approvalsUrl = $"{origin}/approvals";

        // Only requests that were sent to this person and are still open, at facilities that switched text approval on.
        var pendingIds = await _context.ApprovalLink
            .AsNoTracking()
            .Where(l => l.ApproverUserId == approver.Id && l.UsedTimestamp == null && l.ExpiresTimestamp > now)
            .Where(l => l.Timesheet.Status == TimesheetStatusConstants.Submitted
                && facilityIds.Contains(l.Timesheet.Assignment.FacilityId) && l.Timesheet.Assignment.Facility.SmsReplyApproval)
            .Select(l => l.TimesheetId)
            .Distinct()
            .ToListAsync();

        if (pendingIds.Count == 0)
            return "Nothing is waiting for you to approve by text.";

        if (pendingIds.Count > 1)
            return $"You have {pendingIds.Count} timesheets waiting, so none was approved. Review them here: {approvalsUrl}";

        var timesheet = await _context.Timesheet
            .Include(x => x.Assignment).ThenInclude(x => x.Clinician)
            .Include(x => x.Assignment).ThenInclude(x => x.Facility)
            .FirstAsync(x => x.Id == pendingIds[0]);

        if (timesheet.Assignment.Facility.ApproverAttestation)
            return $"{timesheet.Assignment.Facility.Name} asks approvers to sign with their name, so it cannot be approved by text. Open it here: {approvalsUrl}";

        try
        {
            await _payCalculationService.CalculateTimesheet(timesheet.Id);
            await ApprovalRules.SignApproval(_context, _userContextService, timesheet, null, approver.Id, approver.DisplayName, true, now);
            ApprovalRules.DecideTimesheet(_context, timesheet, true, null, approver.Id, approver.DisplayName, true, now);
            await ApprovalRules.CloseLinks(_context, timesheet.Id, now);
            await _context.SaveChangesAsync();
        }
        catch (Exception ex) when (ex is RequestValidationException or EntityNotFoundException)
        {
            _context.ChangeTracker.Clear();
            _logger.LogInformation("Text approval of timesheet {TimesheetId} was not possible.", timesheet.Id);
            return $"That timesheet could not be approved by text. Open it here: {approvalsUrl}";
        }

        var notice = await ApprovalNotices.ForClinician(_context, _settings, timesheet, true, null);
        if (notice is not null)
            await _notificationService.Send(notice);

        var clinician = timesheet.Assignment.Clinician;
        return $"Approved: {clinician.FirstName} {clinician.LastName}, week of {NotificationFormat.Week(timesheet.WeekStart)}. Thank you.";
    }

    private static bool IsYes(string? body)
        => body is not null && body.Trim().TrimEnd('.', '!').Equals("YES", StringComparison.OrdinalIgnoreCase);
}
