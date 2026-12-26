namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A nurse, physician or other clinician who works assignments and records time. May or may not have a sign-in account.
/// </summary>
public class Clinician : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int FirstName = 100;
        public const int LastName = 100;
        public const int Email = 254;
        public const int Phone = 40;
        public const int Npi = 10;
        public const int PayrollFileNumber = 20;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The sign-in account, when the clinician has one. One account per clinician.</summary>
    [Indexed(name: "ClinicianAppUserId", columnIndex: 0, isUnique: true)]
    public Guid? AppUserId { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.FirstName)]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.LastName)]
    [Indexed]
    public string LastName { get; set; } = string.Empty;

    [MaxLength(MaxLengthValues.Email)]
    public string? Email { get; set; }

    [MaxLength(MaxLengthValues.Phone)]
    public string? Phone { get; set; }

    /// <summary>National Provider Identifier, ten digits.</summary>
    [MaxLength(MaxLengthValues.Npi)]
    [Indexed(name: "ClinicianNpi", columnIndex: 0)]
    public string? Npi { get; set; }

    /// <summary>The employee's number in the payroll provider (ADP "File #"). Needed to export a W-2 clinician; unique when set.</summary>
    [MaxLength(MaxLengthValues.PayrollFileNumber)]
    public string? PayrollFileNumber { get; set; }

    /// <summary>W-2 employee or 1099 contractor; decides the default overtime rule and how payroll treats the pay.</summary>
    [Required]
    [EnumConstraint(typeof(WorkerTypeConstants))]
    public WorkerTypeConstants WorkerType { get; set; } = WorkerTypeConstants.W2;

    [Required]
    public bool IsActive { get; set; } = true;

    // Navigation properties
    public virtual AppUser? AppUser { get; set; }
    public virtual ICollection<Assignment> AssignmentList { get; set; } = [];
    public virtual ICollection<ClinicianCredential> ClinicianCredentialList { get; set; } = [];
}
