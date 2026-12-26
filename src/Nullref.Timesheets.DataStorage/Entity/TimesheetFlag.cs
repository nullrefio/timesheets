namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// Something unusual about a timesheet that a person should look at (hours, rest, overlap, punches, expenses). Rewritten whenever the timesheet is submitted or
/// recalculated; the fingerprint says which situation a row stands for, so an acknowledgement survives the rewrite while the situation stays the same.
/// </summary>
public class TimesheetFlag : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Fingerprint = 100;
        public const int Message = 500;
        public const int AcknowledgedByName = 200;
        public const int Note = 500;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "TimesheetFlagFingerprint", columnIndex: 0, isUnique: true)]
    public Guid TimesheetId { get; set; }

    [Required]
    [EnumConstraint(typeof(TimesheetFlagKindConstants))]
    public TimesheetFlagKindConstants Kind { get; set; } = TimesheetFlagKindConstants.Unknown;

    [Required]
    [EnumConstraint(typeof(FlagSeverityConstants))]
    public FlagSeverityConstants Severity { get; set; } = FlagSeverityConstants.Info;

    /// <summary>The shift the flag is about, if it is about one. A bare Guid: the entry can be replaced by a correction.</summary>
    public Guid? ShiftEntryId { get; set; }

    /// <summary>The expense the flag is about, if it is about one.</summary>
    public Guid? ExpenseId { get; set; }

    /// <summary>The kind plus the entry or day it concerns. Unique per timesheet.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Fingerprint)]
    [Indexed(name: "TimesheetFlagFingerprint", columnIndex: 1, isUnique: true)]
    public string Fingerprint { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Message)]
    public string Message { get; set; } = string.Empty;

    public DateTime? AcknowledgedTimestamp { get; set; }

    /// <summary>The approver or staff member who looked. A bare Guid.</summary>
    public Guid? AcknowledgedByUserId { get; set; }

    [MaxLength(MaxLengthValues.AcknowledgedByName)]
    public string? AcknowledgedByName { get; set; }

    [MaxLength(MaxLengthValues.Note)]
    public string? AcknowledgementNote { get; set; }

    // Navigation properties
    public virtual Timesheet Timesheet { get; set; }
}
