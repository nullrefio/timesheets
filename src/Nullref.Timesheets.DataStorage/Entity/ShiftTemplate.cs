namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A named shift pattern on an assignment ("Days 7a-7p"): the clinician picks it in the week grid and the rows fill in.
/// Times are facility-local wall-clock, so the pattern is the same before and after a daylight-saving change.
/// </summary>
public class ShiftTemplate : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 60;
        public const int Unit = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid AssignmentId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    /// <summary>Local wall-clock start, as minutes after midnight (0 to 1439).</summary>
    [Required]
    public int StartMinute { get; set; }

    /// <summary>Wall-clock length in minutes (a pattern that crosses midnight is simply longer than the time left in the day).</summary>
    [Required]
    public int DurationMinutes { get; set; }

    [Required]
    public int UnpaidBreakMinutes { get; set; }

    [Required]
    [EnumConstraint(typeof(ShiftTypeConstants))]
    public ShiftTypeConstants ShiftType { get; set; } = ShiftTypeConstants.Regular;

    [MaxLength(MaxLengthValues.Unit)]
    public string? Unit { get; set; }

    // Navigation properties
    public virtual Assignment Assignment { get; set; }
}
