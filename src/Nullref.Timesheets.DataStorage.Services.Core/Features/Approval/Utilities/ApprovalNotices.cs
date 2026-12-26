using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;

/// <summary>The message a clinician gets when their timesheet is decided, shared by every way of deciding (signed in, emailed link, text reply).</summary>
public static class ApprovalNotices
{
    /// <summary>Null when the clinician has no address to write to. Needs <c>Assignment.Clinician</c> and <c>Assignment.Facility</c> loaded.</summary>
    public static async Task<NotificationRequest?> ForClinician(
        DataContext context, ApprovalLinkSettings settings, DbEntity.Timesheet timesheet, bool approved, string? reason)
    {
        var clinician = timesheet.Assignment.Clinician;
        if (string.IsNullOrEmpty(clinician.Email))
            return null;

        var entries = await context.ShiftEntry.AsNoTracking().Where(x => x.TimesheetId == timesheet.Id).ToListAsync();
        var origin = settings.WebsiteBaseUrl.TrimEnd('/');
        return new NotificationRequest
        {
            Kind = approved ? NotificationKindConstants.TimesheetApproved : NotificationKindConstants.TimesheetRejected,
            RecipientUserId = clinician.AppUserId,
            Email = clinician.Email,
            Name = $"{clinician.FirstName} {clinician.LastName}",
            RelatedEntityType = "Timesheet",
            RelatedEntityId = timesheet.Id,
            Data = new NotificationData()
                .With("week", NotificationFormat.Week(timesheet.WeekStart))
                .With("facility", timesheet.Assignment.Facility.Name)
                .With("hours", NotificationFormat.Hours(entries))
                .With("reason", reason)
                .With("url", $"{origin}/timesheets/{timesheet.Id}")
                .With("shortUrl", $"{origin}/timesheets/{timesheet.Id}"),
        };
    }
}
