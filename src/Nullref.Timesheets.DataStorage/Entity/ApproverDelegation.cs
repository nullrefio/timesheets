namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// An approver who is out of office: from the start date to the end date (both inclusive) the delegate is asked as well, and can decide
/// the timesheets the approver would. Null facility means every facility the approver is linked to.
/// </summary>
public class ApproverDelegation : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid FromUserId { get; set; }

    [Required]
    [Indexed]
    public Guid ToUserId { get; set; }

    [Indexed]
    public Guid? FacilityId { get; set; }

    [Required]
    public DateOnly StartDate { get; set; }

    [Required]
    public DateOnly EndDate { get; set; }

    // Navigation properties
    public virtual AppUser FromUser { get; set; }
    public virtual AppUser ToUser { get; set; }
    public virtual Facility? Facility { get; set; }
}
