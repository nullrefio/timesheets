namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// One email or text message the system sent (or kept, when it was not handed to a provider). Every message is stored and shows in the
/// recipient's in-app inbox. The body of an approval request holds a live approval link, so rows are readable only by the recipient and Admin.
/// </summary>
public class NotificationMessage : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int RecipientName = 200;
        public const int RecipientAddress = 254;
        public const int Subject = 300;
        public const int RelatedEntityType = 50;
        public const int ProviderMessageId = 100;
        public const int ProviderStatus = 50;
        public const int LastError = 500;
        public const int CcAddresses = 1000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>When the message was queued, by the application clock (so seeded history can be dated in the past).</summary>
    [Required]
    [Indexed(name: "NotificationMessageQueued", columnIndex: 0)]
    public DateTime QueuedTimestamp { get; set; }

    [Required]
    [EnumConstraint(typeof(NotificationKindConstants))]
    public NotificationKindConstants Kind { get; set; } = NotificationKindConstants.Unknown;

    [Required]
    [EnumConstraint(typeof(NotificationChannelConstants))]
    public NotificationChannelConstants Channel { get; set; } = NotificationChannelConstants.Unknown;

    /// <summary>The account whose inbox shows the message. A bare Guid: null for a recipient with no account (a facility billing contact).</summary>
    [Indexed(name: "NotificationMessageRecipient", columnIndex: 0)]
    public Guid? RecipientUserId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.RecipientName)]
    public string RecipientName { get; set; } = string.Empty;

    /// <summary>The email address, or the E.164 phone number for a text.</summary>
    [Required]
    [MaxLength(MaxLengthValues.RecipientAddress)]
    public string RecipientAddress { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Subject)]
    public string Subject { get; set; } = string.Empty;

    /// <summary>Other addresses copied on an email, separated by semicolons. Null for none.</summary>
    [MaxLength(MaxLengthValues.CcAddresses)]
    public string? CcAddresses { get; set; }

    /// <summary>The HTML email body. Null for a text.</summary>
    [MaxLengthUnbounded]
    public string? HtmlBody { get; set; }

    /// <summary>The plain-text alternative of an email, or the text of an SMS.</summary>
    [Required(AllowEmptyStrings = true)]
    [MaxLengthUnbounded]
    public string TextBody { get; set; } = string.Empty;

    /// <summary>What the message is about (<c>Timesheet</c>, <c>Invoice</c>), so a history can list its messages.</summary>
    [MaxLength(MaxLengthValues.RelatedEntityType)]
    [Indexed(name: "NotificationMessageRelated", columnIndex: 0)]
    public string? RelatedEntityType { get; set; }

    [Indexed(name: "NotificationMessageRelated", columnIndex: 1)]
    public Guid? RelatedEntityId { get; set; }

    [Required]
    [EnumConstraint(typeof(NotificationDeliveryStatusConstants))]
    [Indexed(name: "NotificationMessageDelivery", columnIndex: 0)]
    public NotificationDeliveryStatusConstants DeliveryStatus { get; set; } = NotificationDeliveryStatusConstants.Pending;

    [Required]
    public int AttemptCount { get; set; }

    /// <summary>When the dispatch job may next try a pending message; null when nothing is waiting.</summary>
    [Indexed(name: "NotificationMessageDelivery", columnIndex: 1)]
    public DateTime? NextAttemptTimestamp { get; set; }

    public DateTime? SentTimestamp { get; set; }

    [MaxLength(MaxLengthValues.ProviderMessageId)]
    [Indexed(name: "NotificationMessageProviderId", columnIndex: 0)]
    public string? ProviderMessageId { get; set; }

    /// <summary>The provider's own status word (<c>queued</c>, <c>delivered</c>, <c>undelivered</c>).</summary>
    [MaxLength(MaxLengthValues.ProviderStatus)]
    public string? ProviderStatus { get; set; }

    [MaxLength(MaxLengthValues.LastError)]
    public string? LastError { get; set; }

    public DateTime? ReadTimestamp { get; set; }
}
