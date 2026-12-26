namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A set of rates in force for an assignment between two dates. A rate type may appear on only one card for any date (see RateCardService).
/// </summary>
public class RateCard : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "RateCardAssignmentFrom", columnIndex: 0)]
    public Guid AssignmentId { get; set; }

    [Required]
    [Indexed(name: "RateCardAssignmentFrom", columnIndex: 1)]
    public DateOnly EffectiveFrom { get; set; }

    /// <summary>Last day the card applies, inclusive; null for open-ended.</summary>
    public DateOnly? EffectiveTo { get; set; }

    [MaxLength(MaxLengthValues.Name)]
    public string? Name { get; set; }

    // Navigation properties
    public virtual Assignment Assignment { get; set; }
    public virtual ICollection<RateLine> RateLineList { get; set; } = [];
}
