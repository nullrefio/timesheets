namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>One credential a clinician holds: its dates, the uploaded document, and who verified it.</summary>
public class ClinicianCredential : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int State = 2;
        public const int Number = 100;
        public const int FileName = 260;
        public const int ContentType = 100;
        public const int VerifiedByName = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ClinicianId { get; set; }

    [Required]
    [Indexed]
    public Guid CredentialTypeId { get; set; }

    /// <summary>The issuing state, for a type that requires one.</summary>
    [MaxLength(MaxLengthValues.State)]
    public string? State { get; set; }

    [MaxLength(MaxLengthValues.Number)]
    public string? Number { get; set; }

    public DateOnly? IssuedDate { get; set; }

    /// <summary>The last day the credential is valid. Null: it does not expire.</summary>
    [Indexed]
    public DateOnly? ExpiresDate { get; set; }

    [MaxLength(MaxLengthValues.FileName)]
    public string? FileName { get; set; }

    [MaxLength(MaxLengthValues.ContentType)]
    public string? ContentType { get; set; }

    public int? SizeBytes { get; set; }

    [MaxLengthUnbounded]
    public byte[]? Content { get; set; }

    /// <summary>The staff account that checked the document. A bare Guid, so history outlives the account.</summary>
    public Guid? VerifiedByUserId { get; set; }

    [MaxLength(MaxLengthValues.VerifiedByName)]
    public string? VerifiedByName { get; set; }

    public DateTime? VerifiedTimestamp { get; set; }

    /// <summary>The expiry thresholds (days) already reminded about, comma separated, so a reminder goes once.</summary>
    [MaxLength(20)]
    public string? RemindedAt { get; set; }

    // Navigation properties
    public virtual Clinician Clinician { get; set; }
    public virtual CredentialType CredentialType { get; set; }
}
