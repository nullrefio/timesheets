namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A facility's limits for one expense type. Applied when an expense is saved. A type with no row has no cap and the default
/// receipt threshold.
/// </summary>
public class ExpensePolicy : AuditableEntityBase
{
    /// <summary>The receipt threshold when a facility has set none: an expense over this amount needs a receipt.</summary>
    public const decimal DefaultReceiptRequiredOver = 75m;

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid FacilityId { get; set; }

    [Required]
    [EnumConstraint(typeof(ExpenseTypeConstants))]
    public ExpenseTypeConstants ExpenseType { get; set; } = ExpenseTypeConstants.Other;

    /// <summary>The most one expense of this type may cost. Null: no cap.</summary>
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal? MaxPerItem { get; set; }

    /// <summary>The most expenses of this type may cost together on one day. Null: no cap.</summary>
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal? MaxPerDay { get; set; }

    /// <summary>An expense over this amount needs a receipt. Null: the default of $75.</summary>
    [Column(TypeName = DatabaseConstantValues.MoneyColumnType)]
    public decimal? ReceiptRequiredOver { get; set; }

    // Navigation properties
    public virtual Facility Facility { get; set; }
}
