namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// Who may approve a facility's timesheets: an Approver-role account linked to a facility. Approvers see only the facilities they are linked to.
/// </summary>
public class FacilityApprover : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "FacilityApproverFacilityUser", columnIndex: 0, isUnique: true)]
    public Guid FacilityId { get; set; }

    [Required]
    [Indexed(name: "FacilityApproverFacilityUser", columnIndex: 1, isUnique: true)]
    [Indexed(name: "FacilityApproverAppUser", columnIndex: 0)]
    public Guid AppUserId { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    /// <summary>A backup is asked only after the primary approvers have not answered for a while. Backups can decide at any time.</summary>
    [Required]
    public bool IsBackup { get; set; }

    // Navigation properties
    public virtual Facility Facility { get; set; }
    public virtual AppUser AppUser { get; set; }
}
