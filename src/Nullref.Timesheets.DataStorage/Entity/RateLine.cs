namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// The pay rate and bill rate for one rate type on a rate card. Hourly types are USD per hour; flat types are USD per shift or per day.
/// </summary>
public class RateLine : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "RateLineCardType", columnIndex: 0, isUnique: true)]
    public Guid RateCardId { get; set; }

    [Required]
    [EnumConstraint(typeof(RateTypeConstants))]
    [Indexed(name: "RateLineCardType", columnIndex: 1, isUnique: true)]
    public RateTypeConstants RateType { get; set; } = RateTypeConstants.Regular;

    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal PayRate { get; set; }

    [Required]
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal BillRate { get; set; }

    /// <summary>For a stipend rate type: whether the rate is paid per worked day or per week. Null for every other rate type. No <c>[EnumConstraint]</c>: it rejects null.</summary>
    public StipendUnitConstants? StipendUnit { get; set; }

    // Navigation properties
    public virtual RateCard RateCard { get; set; }
}
