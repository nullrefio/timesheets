namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// One shift worked. Start and end are instants (UTC); the facility's zone gives them their local day. Approved time is never edited: a correction is a new entry that replaces this one (AdjustsEntryId).
/// </summary>
public class ShiftEntry : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Unit = 100;
        public const int Note = 1000;
        public const int AdjustmentReason = 1000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "ShiftEntryTimesheet", columnIndex: 0)]
    [Indexed(name: "ShiftEntryTimesheetStart", columnIndex: 0)]
    public Guid TimesheetId { get; set; }

    /// <summary>Start instant, UTC.</summary>
    [Required]
    [Indexed(name: "ShiftEntryTimesheetStart", columnIndex: 1)]
    public DateTime StartTimestamp { get; set; }

    /// <summary>End instant, UTC.</summary>
    [Required]
    public DateTime EndTimestamp { get; set; }

    [Required]
    public int UnpaidBreakMinutes { get; set; }

    [Required]
    [EnumConstraint(typeof(ShiftTypeConstants))]
    public ShiftTypeConstants ShiftType { get; set; } = ShiftTypeConstants.Regular;

    /// <summary>Ward or unit worked.</summary>
    [MaxLength(MaxLengthValues.Unit)]
    public string? Unit { get; set; }

    [MaxLength(MaxLengthValues.Note)]
    public string? Note { get; set; }

    /// <summary>The entry this one replaces. Null for an ordinary entry.</summary>
    [Indexed]
    public Guid? AdjustsEntryId { get; set; }

    /// <summary>A void adjustment removes the entry it adjusts and replaces it with nothing.</summary>
    [Required]
    public bool IsVoid { get; set; }

    [Required]
    [EnumConstraint(typeof(CorrectionStatusConstants))]
    public CorrectionStatusConstants CorrectionStatus { get; set; } = CorrectionStatusConstants.NotApplicable;

    /// <summary>Why the correction was made. Required on an adjustment.</summary>
    [MaxLength(MaxLengthValues.AdjustmentReason)]
    public string? AdjustmentReason { get; set; }

    // Navigation properties
    public virtual Timesheet Timesheet { get; set; }
    public virtual ShiftEntry? AdjustsEntry { get; set; }
    public virtual ICollection<ShiftEntry> AdjustmentList { get; set; } = [];
}
