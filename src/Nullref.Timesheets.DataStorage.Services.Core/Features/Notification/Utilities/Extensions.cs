using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

public static class Extensions
{
    private const int PreviewLength = 140;

    public static MessageModel ToModel(this DbEntity.NotificationMessage message, string text)
    {
        var model = new MessageModel();
        model.Fill(message, text);
        return model;
    }

    public static void Fill(this MessageModel model, DbEntity.NotificationMessage message, string text)
    {
        var preview = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        model.MessageId = message.Id;
        model.Kind = message.Kind;
        model.Channel = message.Channel;
        model.RecipientName = message.RecipientName;
        model.RecipientAddress = message.RecipientAddress;
        model.Subject = message.Subject;
        model.Preview = preview.Length > PreviewLength ? preview[..PreviewLength] + "…" : preview;
        model.CreatedUtc = message.QueuedTimestamp.ToLocalDateTime();
        model.ReadUtc = message.ReadTimestamp?.ToLocalDateTime();
        model.DeliveryStatus = message.DeliveryStatus;
        model.ProviderStatus = message.ProviderStatus;
        model.RelatedEntityType = message.RelatedEntityType;
        model.RelatedEntityId = message.RelatedEntityId;
        model.RecipientUserId = message.RecipientUserId;
    }

    public static NotificationSettingsModel ToModel(this DbEntity.AppUser user, List<DbEntity.NotificationPreference> preferences)
        => new()
        {
            PhoneNumber = user.PhoneE164 is null ? null : PhoneNumber.Display(user.PhoneE164),
            SmsConsent = user.SmsOptInTimestamp is not null,
            SmsConsentUtc = user.SmsOptInTimestamp?.ToLocalDateTime(),
            ConsentText = NotificationDefaults.SmsConsentText,
            Preferences = NotificationDefaults.Kinds.Select(k =>
            {
                var saved = preferences.FirstOrDefault(x => x.Kind == k.Kind);
                return new NotificationPreferenceModel
                {
                    Kind = k.Kind,
                    Label = k.Label,
                    Description = k.Description,
                    EmailOn = k.Locked || (saved?.EmailOn ?? NotificationDefaults.For(k.Kind, user.Role).Email),
                    SmsOn = user.SmsOptInTimestamp is not null && (saved?.SmsOn ?? NotificationDefaults.For(k.Kind, user.Role).Sms),
                    EmailLocked = k.Locked,
                };
            }).ToList(),
        };
}
