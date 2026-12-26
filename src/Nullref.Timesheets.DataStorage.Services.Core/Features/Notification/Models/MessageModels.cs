using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;

/// <summary>One message in an inbox list: who, what, when, and how it travelled. The body is on <see cref="MessageDetailModel"/>.</summary>
[ReadOnly(true)]
public class MessageModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.NotificationMessage.Id))]
    public Guid MessageId { get; internal set; }

    [Required]
    [EnumDataType(typeof(NotificationKindConstants))]
    [Sortable]
    public NotificationKindConstants Kind { get; internal set; }

    [Required]
    [EnumDataType(typeof(NotificationChannelConstants))]
    [Sortable]
    public NotificationChannelConstants Channel { get; internal set; }

    [Required]
    [MaxLength(DbEntity.NotificationMessage.MaxLengthValues.RecipientName)]
    [Sortable]
    public string RecipientName { get; internal set; } = string.Empty;

    /// <summary>The email address, or the phone number for a text.</summary>
    [Required]
    [MaxLength(DbEntity.NotificationMessage.MaxLengthValues.RecipientAddress)]
    public string RecipientAddress { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.NotificationMessage.MaxLengthValues.Subject)]
    [Sortable]
    public string Subject { get; internal set; } = string.Empty;

    /// <summary>The first words of the plain-text body, for the list.</summary>
    [Required(AllowEmptyStrings = true)]
    [MaxLength(200)]
    public string Preview { get; internal set; } = string.Empty;

    [Required]
    [LocalDateTimeRange]
    [Sortable(IsDefault = true, IsDefaultAsc = false, MappedField = nameof(DbEntity.NotificationMessage.QueuedTimestamp))]
    public LocalDateTime CreatedUtc { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? ReadUtc { get; internal set; }

    [Required]
    [EnumDataType(typeof(NotificationDeliveryStatusConstants))]
    [Sortable]
    public NotificationDeliveryStatusConstants DeliveryStatus { get; internal set; }

    /// <summary>The provider's own status word, when it has reported one (<c>delivered</c>, <c>undelivered</c>).</summary>
    [MaxLength(DbEntity.NotificationMessage.MaxLengthValues.ProviderStatus)]
    public string? ProviderStatus { get; internal set; }

    [MaxLength(DbEntity.NotificationMessage.MaxLengthValues.RelatedEntityType)]
    public string? RelatedEntityType { get; internal set; }

    public Guid? RelatedEntityId { get; internal set; }

    /// <summary>The account whose inbox holds the message; null for a recipient with no account.</summary>
    public Guid? RecipientUserId { get; internal set; }
}

/// <summary>A message with its body. The HTML is rendered in the browser inside a sandboxed frame.</summary>
[ReadOnly(true)]
public class MessageDetailModel : MessageModel
{
    public string? HtmlBody { get; internal set; }

    [Required(AllowEmptyStrings = true)]
    public string TextBody { get; internal set; } = string.Empty;
}

/// <summary>How many unread messages the caller has.</summary>
[ReadOnly(true)]
public class UnreadMessageCountModel : AbstractValidatableModel, IModel
{
    [Required]
    public int Count { get; internal set; }
}

/// <summary>One page of messages. The caller's own inbox unless <see cref="AllRecipients"/> is set (Admin only).</summary>
public class MessageQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    [EnumDataType(typeof(NotificationChannelConstants))]
    public NotificationChannelConstants? Channel { get; set; }

    [EnumDataType(typeof(NotificationKindConstants))]
    public NotificationKindConstants? Kind { get; set; }

    /// <summary>Everyone's messages instead of the caller's. Needs <c>UserView</c>.</summary>
    public bool AllRecipients { get; set; }

    /// <summary>With <see cref="AllRecipients"/>: only this person's messages.</summary>
    public Guid? RecipientUserId { get; set; }

    public bool UnreadOnly { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>One kind of message and whether this person gets it by email and by text.</summary>
[ReadOnly(true)]
public class NotificationPreferenceModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(NotificationKindConstants))]
    public NotificationKindConstants Kind { get; internal set; }

    [Required]
    [MaxLength(100)]
    public string Label { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(200)]
    public string Description { get; internal set; } = string.Empty;

    [Required]
    public bool EmailOn { get; internal set; }

    [Required]
    public bool SmsOn { get; internal set; }

    /// <summary>True for account-security messages that always go by email.</summary>
    [Required]
    public bool EmailLocked { get; internal set; }
}

/// <summary>The caller's number, text consent and per-kind choices.</summary>
[ReadOnly(true)]
public class NotificationSettingsModel : AbstractValidatableModel, IModel
{
    /// <summary>The number as shown, e.g. <c>(202) 555-0143</c>.</summary>
    [MaxLength(40)]
    public string? PhoneNumber { get; internal set; }

    /// <summary>True when the person agreed to texts. Texts are only sent while this is true and a number is set.</summary>
    [Required]
    public bool SmsConsent { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? SmsConsentUtc { get; internal set; }

    /// <summary>The wording shown beside the checkbox, which is what is stored when the person agrees.</summary>
    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.SmsConsentText)]
    public string ConsentText { get; internal set; } = string.Empty;

    [Required]
    public List<NotificationPreferenceModel> Preferences { get; internal set; } = [];
}

public class UpdateNotificationPreferenceModel : IValidatableObject, IModel
{
    [Required]
    [EnumDataType(typeof(NotificationKindConstants))]
    public NotificationKindConstants Kind { get; set; }

    public bool EmailOn { get; set; }

    public bool SmsOn { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Kind == NotificationKindConstants.Unknown)
            yield return new ValidationResult("Choose a kind of message.", [nameof(Kind)]);
    }
}

public class UpdateNotificationSettingsModel : IValidatableObject, IModel
{
    /// <summary>Any common way to write a number; it is stored as E.164. Empty removes it.</summary>
    [MaxLength(40)]
    [AutoTrim]
    public string? PhoneNumber { get; set; }

    /// <summary>True when the person ticked the consent box for texts.</summary>
    public bool SmsConsent { get; set; }

    [Required]
    public List<UpdateNotificationPreferenceModel> Preferences { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrWhiteSpace(PhoneNumber) && PhoneNumber.TryNormalizeOrNull() is null)
            yield return new ValidationResult("Enter a phone number with area code, for example (202) 555-0143.", [nameof(PhoneNumber)]);

        if (SmsConsent && string.IsNullOrWhiteSpace(PhoneNumber))
            yield return new ValidationResult("Add a mobile number to receive texts.", [nameof(PhoneNumber)]);

        if (Preferences.Any(x => x.SmsOn) && !SmsConsent)
            yield return new ValidationResult("Agree to receive texts before turning any on.", [nameof(SmsConsent)]);

        foreach (var duplicate in Preferences.GroupBy(x => x.Kind).Where(x => x.Count() > 1))
            yield return new ValidationResult($"{duplicate.Key} appears more than once.", [nameof(Preferences)]);
    }
}

/// <summary>Twilio's delivery-status callback, as posted. The signature is checked against the exact URL and form fields.</summary>
public class UpdateTwilioStatusModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(2000)]
    public string Url { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Signature { get; set; }

    [Required]
    public Dictionary<string, string> Form { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>A text received on the Twilio number, as posted. The signature is checked against the exact URL and form fields.</summary>
public class ReceiveTwilioReplyModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(2000)]
    public string Url { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Signature { get; set; }

    [Required]
    public Dictionary<string, string> Form { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>What to text back, if anything.</summary>
[ReadOnly(true)]
public class TwilioReplyModel : AbstractValidatableModel, IModel
{
    [MaxLength(1000)]
    public string? Message { get; internal set; }
}

internal static class PhoneExtensions
{
    public static string? TryNormalizeOrNull(this string text) => PhoneNumber.TryNormalize(text);
}
