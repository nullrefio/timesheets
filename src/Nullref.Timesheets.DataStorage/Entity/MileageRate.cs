namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A per-mile rate that applies from a date. The most recent row on or before an expense's date wins, so a rate change on 1 January
/// never reprices an earlier expense. Pay uses the assignment's row if there is one, else the default; billing uses the facility's
/// row if there is one, else the default.
/// </summary>
public class MileageRate : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [EnumConstraint(typeof(MileageRateScopeConstants))]
    public MileageRateScopeConstants Scope { get; set; } = MileageRateScopeConstants.Default;

    /// <summary>Set for a Facility-scope row.</summary>
    [Indexed]
    public Guid? FacilityId { get; set; }

    /// <summary>Set for an Assignment-scope row.</summary>
    [Indexed]
    public Guid? AssignmentId { get; set; }

    /// <summary>First facility-local day the rate applies to.</summary>
    [Required]
    public DateOnly EffectiveFrom { get; set; }

    /// <summary>Cents per mile to three decimals (72.5 is 72.5 cents).</summary>
    [Required]
    [Column(TypeName = "numeric(8,3)")]
    public decimal CentsPerMile { get; set; }

    // Navigation properties
    public virtual Facility? Facility { get; set; }
    public virtual Assignment? Assignment { get; set; }
}
