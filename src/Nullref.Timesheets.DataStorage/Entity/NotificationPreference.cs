namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// Whether one account gets one kind of message by email and by text. A kind with no row uses the kind's default.
/// </summary>
public class NotificationPreference : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "NotificationPreferenceUserKind", columnIndex: 0, isUnique: true)]
    public Guid AppUserId { get; set; }

    [Required]
    [EnumConstraint(typeof(NotificationKindConstants))]
    [Indexed(name: "NotificationPreferenceUserKind", columnIndex: 1, isUnique: true)]
    public NotificationKindConstants Kind { get; set; } = NotificationKindConstants.Unknown;

    [Required]
    public bool EmailOn { get; set; } = true;

    [Required]
    public bool SmsOn { get; set; }
}
