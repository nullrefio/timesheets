namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// Append-only history of a timesheet: every submit, approve, reject and correction, with who and when. Never updated or deleted.
/// </summary>
public class ApprovalEvent : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int ActorName = 200;
        public const int Reason = 2000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "ApprovalEventTimesheetTime", columnIndex: 0)]
    public Guid TimesheetId { get; set; }

    [Required]
    [EnumConstraint(typeof(ApprovalEventTypeConstants))]
    public ApprovalEventTypeConstants EventType { get; set; } = ApprovalEventTypeConstants.Submitted;

    [Required]
    [Indexed(name: "ApprovalEventTimesheetTime", columnIndex: 1)]
    public DateTime OccurredTimestamp { get; set; }

    /// <summary>The acting account. A bare Guid with no FK, so history outlives the account.</summary>
    public Guid? ActorUserId { get; set; }

    /// <summary>Name of the actor at the time, kept as a snapshot.</summary>
    [Required]
    [MaxLength(MaxLengthValues.ActorName)]
    public string ActorName { get; set; } = string.Empty;

    /// <summary>True when the approver acted from an emailed private link rather than a signed-in session.</summary>
    [Required]
    public bool ViaApprovalLink { get; set; }

    [MaxLength(MaxLengthValues.Reason)]
    public string? Reason { get; set; }

    /// <summary>The correction entry this event concerns, when it concerns one. A bare Guid.</summary>
    public Guid? ShiftEntryId { get; set; }

    /// <summary>The expense correction this event concerns, when it concerns one. A bare Guid.</summary>
    public Guid? ExpenseId { get; set; }

    // Navigation properties
    public virtual Timesheet Timesheet { get; set; }
}
