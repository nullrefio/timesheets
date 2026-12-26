namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// One change worth answering for later: a rate card edit, an invoice issued or voided, a payroll export, a user admin action, an assignment
/// or facility edit. Append-only. Approvals, signatures, overtime rule changes and payments already have their own history tables and are
/// not repeated here; the audit trail reads them in place.
/// </summary>
public class AuditEvent : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int ActorName = 200;
        public const int IpAddress = 64;
        public const int Summary = 500;
        public const int ChangesJson = 8000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public DateTime OccurredTimestamp { get; set; }

    /// <summary>The acting account. A bare Guid with no FK, so history outlives the account. Null for the system.</summary>
    public Guid? ActorUserId { get; set; }

    /// <summary>Name of the actor at the time, kept as a snapshot.</summary>
    [Required]
    [MaxLength(MaxLengthValues.ActorName)]
    public string ActorName { get; set; } = string.Empty;

    /// <summary>The actor's role at the time. Null for the system.</summary>
    [EnumConstraint(typeof(UserRoleConstants))]
    public UserRoleConstants? ActorRole { get; set; }

    [MaxLength(MaxLengthValues.IpAddress)]
    public string? IpAddress { get; set; }

    [Required]
    [EnumConstraint(typeof(AuditEntityKindConstants))]
    [Indexed(name: "AuditEventEntity", columnIndex: 0)]
    public AuditEntityKindConstants EntityKind { get; set; } = AuditEntityKindConstants.Unknown;

    [Required]
    [Indexed(name: "AuditEventEntity", columnIndex: 1)]
    public Guid EntityId { get; set; }

    /// <summary>The assignment this change belongs to, when it has one, so an assignment's trail can include its rate cards. A bare Guid.</summary>
    [Indexed]
    public Guid? AssignmentId { get; set; }

    [Required]
    [EnumConstraint(typeof(AuditActionConstants))]
    public AuditActionConstants Action { get; set; } = AuditActionConstants.Unknown;

    [Required]
    [MaxLength(MaxLengthValues.Summary)]
    public string Summary { get; set; } = string.Empty;

    /// <summary>JSON array of <c>{ "field", "before", "after" }</c> for the fields that changed; null when the action has no before and after.</summary>
    [MaxLength(MaxLengthValues.ChangesJson)]
    public string? ChangesJson { get; set; }
}
