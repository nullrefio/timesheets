namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A person at a facility who is sent its invoices, besides the main billing contact on the facility itself. A cc contact is copied on the
/// message to the main contact; any other contact gets a message of their own.
/// </summary>
public class FacilityBillingContact : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 200;
        public const int Email = 254;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid FacilityId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.Email)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public bool IsCc { get; set; } = true;

    // Navigation properties
    public virtual Facility Facility { get; set; }
}
