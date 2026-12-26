using Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;

namespace Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// Tells a clinician when a credential is 30, 14 and 7 days from expiring (PLAN.md Step 38), and tells the agency's account managers
/// once a day which credentials were newly reminded about. Each threshold goes once per credential: the credential row records the ones already sent,
/// and renewing it (a new expiry date) clears them. A clinician with no account is written to at the address on their record.
/// </summary>
/// <remarks>The data model has no link from a clinician to one account manager, so every active account manager gets the same summary.</remarks>
[ScopedLifetime]
public class CredentialExpiryJob : RecurringJobBase
{
    private const string RelatedType = "ClinicianCredential";

    private readonly INotificationService _notifications;
    private readonly ApprovalLinkSettings _settings;

    public CredentialExpiryJob(IServiceConfiguration serviceConfiguration, INotificationService notifications, ApprovalLinkSettings settings)
        : base(serviceConfiguration)
    {
        _notifications = notifications.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    // 13:00 UTC every day: the morning in the US, after the nightly jobs.
    public override string CronExpression => "0 0 13 * * *";

    public override async Task Process()
    {
        var sent = await Remind();
        _logger.LogInformation("Credential expiry: {Count} reminders sent.", sent);
    }

    /// <summary>Sends this run's reminders and returns how many credentials were reminded about.</summary>
    public async Task<int> Remind()
    {
        var today = DateOnly.FromDateTime(_dateService.CurrentDate);
        var horizon = today.AddDays(CredentialRules.ReminderDays.Max());
        var url = $"{_settings.WebsiteBaseUrl.TrimEnd('/')}/credentials";

        var due = await _context.ClinicianCredential
            .Where(x => x.ExpiresDate != null && x.ExpiresDate >= today && x.ExpiresDate <= horizon && x.Clinician.IsActive && x.CredentialType.IsActive)
            .Select(x => new
            {
                Credential = x,
                Type = x.CredentialType.Name,
                x.Clinician.FirstName,
                x.Clinician.LastName,
                x.Clinician.Email,
                x.Clinician.AppUserId,
            })
            .ToListAsync();

        var summary = new List<string>();
        foreach (var item in due)
        {
            var credential = item.Credential;
            var days = credential.ExpiresDate!.Value.DayNumber - today.DayNumber;
            var threshold = CredentialRules.ReminderDays.Where(d => days <= d).Min();
            var already = (credential.RemindedAt ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToHashSet();
            if (already.Contains(threshold))
                continue;

            var expires = credential.ExpiresDate.Value.ToString("MMM d, yyyy", System.Globalization.CultureInfo.InvariantCulture);
            var when = days == 0 ? "today" : days == 1 ? "in 1 day" : $"in {days} days";
            var name = item.FirstName;

            await _notifications.Send(new NotificationRequest
            {
                Kind = NotificationKindConstants.CredentialExpiring,
                RecipientUserId = item.AppUserId,
                Email = item.Email,
                Name = name,
                RelatedEntityType = RelatedType,
                RelatedEntityId = credential.Id,
                Data = new NotificationData()
                    .With("name", name)
                    .With("subject", $"{item.Type} expires {expires}")
                    .With("preheader", $"Renew it before {expires}.")
                    .With("summary", $"your {item.Type} expires on {expires} ({when}).")
                    .With("advice", "Upload the renewed document so your next shifts are not held up.")
                    .With("smsText", $"Your {item.Type} expires {credential.ExpiresDate.Value:MMM d}. Upload the renewal:")
                    .With("url", url).With("shortUrl", url),
            });

            // Mark every threshold at or above this one as sent, so a credential first seen at 10 days is not reminded again at 7 for the 14.
            foreach (var d in CredentialRules.ReminderDays.Where(d => d >= threshold))
                already.Add(d);
            credential.RemindedAt = string.Join(',', already.OrderDescending());
            summary.Add($"{item.FirstName} {item.LastName}: {item.Type} expires {expires} ({when})");
        }

        await _context.SaveChangesAsync();

        if (summary.Count > 0)
            await TellAccountManagers(summary, url);

        return summary.Count;
    }

    private async Task TellAccountManagers(List<string> summary, string url)
    {
        var managers = await _context.AppUser.AsNoTracking()
            .Where(x => x.Role == UserRoleConstants.AccountManager && x.IsActive)
            .Select(x => new { x.Id, x.DisplayName })
            .ToListAsync();

        var shown = string.Join("; ", summary.Take(8)) + (summary.Count > 8 ? $"; and {summary.Count - 8} more" : string.Empty);
        foreach (var manager in managers)
        {
            await _notifications.Send(new NotificationRequest
            {
                Kind = NotificationKindConstants.CredentialExpiring,
                RecipientUserId = manager.Id,
                Name = manager.DisplayName,
                Data = new NotificationData()
                    .With("name", manager.DisplayName)
                    .With("subject", summary.Count == 1 ? "A clinician credential is expiring" : $"{summary.Count} clinician credentials are expiring")
                    .With("preheader", "Reminders went out to the clinicians today.")
                    .With("summary", $"{summary.Count} credential{(summary.Count == 1 ? " is" : "s are")} close to expiring: {shown}.")
                    .With("smsText", $"{summary.Count} clinician credential{(summary.Count == 1 ? " is" : "s are")} close to expiring.")
                    .With("advice", "The clinicians have been reminded. Follow up if a renewal is not uploaded in time; shifts after the expiry will be held at submit.")
                    .With("url", url).With("shortUrl", url),
            });
        }
    }
}
