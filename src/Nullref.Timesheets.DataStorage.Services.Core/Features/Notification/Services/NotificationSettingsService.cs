using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;

public interface INotificationSettingsService
{
    [QueryMethod("Find")]
    Task<NotificationSettingsModel> Get();
    [CommandMethod]
    Task<NotificationSettingsModel> Update(UpdateNotificationSettingsModel model);
}

/// <summary>
/// The signed-in person's own notification settings: their mobile number, the text-message consent (with the wording stored), and email/text per kind of message.
/// </summary>
/// <remarks>
/// Texts are sent only while the account has a number and a stored opt-in. Withdrawing consent clears the opt-in and switches every kind's text off.
/// Account-security kinds always go by email.
/// </remarks>
[ScopedLifetime]
public class NotificationSettingsService : ServiceBase, INotificationSettingsService
{
    public NotificationSettingsService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<NotificationSettingsModel> Get()
    {
        var caller = await GetCaller();
        var preferences = await _context.NotificationPreference.AsNoTracking().Where(x => x.AppUserId == caller.Id).ToListAsync();
        return caller.ToModel(preferences);
    }

    public async Task<NotificationSettingsModel> Update(UpdateNotificationSettingsModel model)
    {
        model.Validate();
        var callerId = (await GetCaller()).Id;
        var user = await _context.AppUser.FirstAsync(x => x.Id == callerId);
        var phone = string.IsNullOrWhiteSpace(model.PhoneNumber) ? null : PhoneNumber.TryNormalize(model.PhoneNumber);

        user.PhoneE164 = phone;
        if (model.SmsConsent && phone is not null)
        {
            if (user.SmsOptInTimestamp is null)
            {
                user.SmsOptInTimestamp = _dateService.CurrentDate;
                user.SmsConsentText = NotificationDefaults.SmsConsentText;
            }
        }
        else
        {
            user.SmsOptInTimestamp = null;
            user.SmsConsentText = null;
        }

        var existing = await _context.NotificationPreference.Where(x => x.AppUserId == user.Id).ToListAsync();
        foreach (var item in model.Preferences)
        {
            var row = existing.FirstOrDefault(x => x.Kind == item.Kind);
            if (row is null)
            {
                row = new DbEntity.NotificationPreference { AppUserId = user.Id, Kind = item.Kind };
                _context.NotificationPreference.Add(row);
                existing.Add(row);
            }

            row.EmailOn = NotificationDefaults.IsLocked(item.Kind) || item.EmailOn;
            row.SmsOn = user.SmsOptInTimestamp is not null && item.SmsOn;
        }

        // Withdrawn consent also switches off every text choice made earlier.
        if (user.SmsOptInTimestamp is null)
            foreach (var row in existing)
                row.SmsOn = false;

        await _context.SaveChangesAsync();
        return user.ToModel(existing);
    }
}
