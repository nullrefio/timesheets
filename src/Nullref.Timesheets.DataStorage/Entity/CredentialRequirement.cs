namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A credential type required of clinicians placed at a facility (a facility default) or on one assignment. Exactly one of
/// <see cref="FacilityId"/> and <see cref="AssignmentId"/> is set; an assignment's requirements add to its facility's.
/// </summary>
public class CredentialRequirement : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Indexed]
    public Guid? FacilityId { get; set; }

    [Indexed]
    public Guid? AssignmentId { get; set; }

    [Required]
    [Indexed]
    public Guid CredentialTypeId { get; set; }

    // Navigation properties
    public virtual Facility? Facility { get; set; }
    public virtual Assignment? Assignment { get; set; }
    public virtual CredentialType CredentialType { get; set; }
}
