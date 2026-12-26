namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// One clock event of a clinician on an assignment: clock in, start or end of a break, clock out. Append-only. Clocking out turns the
/// session into a <c>shift_entry</c> (the punches stay as evidence of how the entry came about).
/// </summary>
public class ClockPunch : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "ClockPunchAssignmentTime", columnIndex: 0)]
    public Guid AssignmentId { get; set; }

    [Required]
    [EnumConstraint(typeof(ClockPunchKindConstants))]
    public ClockPunchKindConstants Kind { get; set; } = ClockPunchKindConstants.ClockIn;

    /// <summary>When the punch happened (server clock, UTC).</summary>
    [Required]
    [Indexed(name: "ClockPunchAssignmentTime", columnIndex: 1)]
    public DateTime PunchTimestamp { get; set; }

    /// <summary>Position the browser reported, when the clinician allowed it.</summary>
    [Column(TypeName = "numeric(9,6)")]
    public decimal? Latitude { get; set; }

    [Column(TypeName = "numeric(9,6)")]
    public decimal? Longitude { get; set; }

    /// <summary>The device's own estimate of how far off the position may be (meters).</summary>
    public int? AccuracyMeters { get; set; }

    [Required]
    [EnumConstraint(typeof(ClockLocationConstants))]
    public ClockLocationConstants LocationStatus { get; set; } = ClockLocationConstants.NotShared;

    /// <summary>Straight-line distance from the facility's coordinates (meters), when both are known.</summary>
    public int? DistanceMeters { get; set; }

    /// <summary>On a clock-out: the shift entry the session produced. A bare Guid with no FK, so deleting the entry keeps the evidence.</summary>
    [Indexed]
    public Guid? ShiftEntryId { get; set; }

    // Navigation properties
    public virtual Assignment Assignment { get; set; }
}
