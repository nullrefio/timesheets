namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>A kind of licence, certificate or clearance a clinician can hold (RN licence, BLS, ACLS, TB test...).</summary>
public class CredentialType : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Name = 100;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; } = string.Empty;

    /// <summary>True for a licence issued per state: the clinician's credential must be for the facility's state to count.</summary>
    [Required]
    public bool RequiresState { get; set; }

    [Required]
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual ICollection<ClinicianCredential> ClinicianCredentialList { get; set; } = [];
    public virtual ICollection<CredentialRequirement> CredentialRequirementList { get; set; } = [];
}
