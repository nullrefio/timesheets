using NodaTime;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Models;

/// <summary>A kind of credential that can be held and required.</summary>
[ReadOnly(true)]
public class CredentialTypeModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid CredentialTypeId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.CredentialType.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    public bool RequiresState { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }
}

public class SaveCredentialTypeModel : IValidatableObject, IModel
{
    [Required]
    [MinLength(2)]
    [MaxLength(DbEntity.CredentialType.MaxLengthValues.Name)]
    [AutoTrim]
    public string Name { get; set; } = string.Empty;

    public bool RequiresState { get; set; }

    public bool IsActive { get; set; } = true;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>A credential a clinician holds.</summary>
[ReadOnly(true)]
public class CredentialModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.ClinicianCredential.Id))]
    public Guid CredentialId { get; internal set; }

    [Required]
    public Guid ClinicianId { get; internal set; }

    [Required]
    public string ClinicianName { get; internal set; } = string.Empty;

    [Required]
    public Guid CredentialTypeId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.CredentialType.MaxLengthValues.Name)]
    public string TypeName { get; internal set; } = string.Empty;

    [Required]
    public bool RequiresState { get; internal set; }

    [MaxLength(DbEntity.ClinicianCredential.MaxLengthValues.State)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.ClinicianCredential.MaxLengthValues.Number)]
    public string? Number { get; internal set; }

    public LocalDate? IssuedDate { get; internal set; }

    /// <summary>The last valid day. Null when the credential does not expire.</summary>
    [Sortable(IsDefault = true, MappedField = nameof(DbEntity.ClinicianCredential.ExpiresDate))]
    public LocalDate? ExpiresDate { get; internal set; }

    /// <summary>Days from
    public int? DaysToExpiry { get; internal set; }

    [Required]
    public bool HasDocument { get; internal set; }

    [MaxLength(DbEntity.ClinicianCredential.MaxLengthValues.FileName)]
    public string? FileName { get; internal set; }

    [MaxLength(DbEntity.ClinicianCredential.MaxLengthValues.VerifiedByName)]
    public string? VerifiedByName { get; internal set; }

    public LocalDateTime? VerifiedUtc { get; internal set; }
}

/// <summary>One page of the credentials that expire within <see cref="Days"/> days, or already have, soonest first.</summary>
public class CredentialExpiringQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    /// <summary>How far ahead to look, 0 to 365.</summary>
    [Range(0, 365)]
    public int Days { get; set; } = 30;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Days is < 0 or > 365)
            yield return new ValidationResult("Days must be between 0 and 365.", [nameof(Days)]);
    }
}

/// <summary>Add or change a credential. The clinician's own entries are unverified until staff check the document.</summary>
public class SaveCredentialModel : IValidatableObject, IModel
{
    [Required]
    public Guid CredentialTypeId { get; set; }

    [MaxLength(DbEntity.ClinicianCredential.MaxLengthValues.State)]
    [AutoTrim]
    public string? State { get; set; }

    [MaxLength(DbEntity.ClinicianCredential.MaxLengthValues.Number)]
    [AutoTrim]
    public string? Number { get; set; }

    [LocalDateRange]
    public LocalDate? IssuedDate { get; set; }

    [LocalDateRange]
    public LocalDate? ExpiresDate { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (IssuedDate is { } issued && ExpiresDate is { } expires && expires < issued)
            yield return new ValidationResult("The credential cannot expire before it was issued.", [nameof(ExpiresDate)]);
    }
}

/// <summary>The credential types required at a facility or on an assignment. For an assignment, <see cref="Inherited"/> are the facility's.</summary>
[ReadOnly(true)]
public class CredentialRequirementsModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<CredentialTypeModel> Required { get; internal set; } = [];

    [Required]
    public List<CredentialTypeModel> Inherited { get; internal set; } = [];

    /// <summary>For a facility: what a submit does about a gap. Null for an assignment, which follows its facility.</summary>
    [EnumDataType(typeof(CredentialGateConstants))]
    public CredentialGateConstants? CredentialGate { get; internal set; }
}

public class SaveCredentialRequirementsModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(30)]
    public List<Guid> CredentialTypeIds { get; set; } = [];

    /// <summary>Facility only: Block or Warn. Null leaves it as it is.</summary>
    [EnumDataType(typeof(CredentialGateConstants))]
    public CredentialGateConstants? CredentialGate { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (CredentialGate is { } gate && gate is not (CredentialGateConstants.Block or CredentialGateConstants.Warn))
            yield return new ValidationResult("Choose Block or Warn.", [nameof(CredentialGate)]);
    }
}

/// <summary>A required credential that did not cover a worked day.</summary>
[ReadOnly(true)]
public class CredentialIssueModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid CredentialTypeId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.CredentialType.MaxLengthValues.Name)]
    public string CredentialType { get; internal set; } = string.Empty;

    /// <summary>The first worked day it did not cover.</summary>
    [Required]
    public LocalDate Date { get; internal set; }

    [Required]
    [EnumDataType(typeof(CredentialIssueKindConstants))]
    public CredentialIssueKindConstants Kind { get; internal set; }

    [Required]
    public string Message { get; internal set; } = string.Empty;
}

public class SaveCredentialGateOverrideModel : IValidatableObject, IModel
{
    [Required]
    [MinLength(5)]
    [MaxLength(DbEntity.ApprovalEvent.MaxLengthValues.Reason - 200)]
    [AutoTrim]
    public string Reason { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>A credential's file, for download.</summary>
[ReadOnly(true)]
public class CredentialDocumentModel : AbstractValidatableModel, IModel
{
    [Required]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    public string ContentType { get; internal set; } = string.Empty;

    [Required]
    public byte[] Content { get; internal set; } = [];
}

public class AddCredentialDocumentModel : IValidatableObject, IModel
{
    public const int MaxBytes = 5 * 1024 * 1024;

    [Required]
    [MaxLength(DbEntity.ClinicianCredential.MaxLengthValues.FileName)]
    [AutoTrim]
    public string FileName { get; set; } = string.Empty;

    /// <summary>The declared type; the service checks it against the file's own signature.</summary>
    [Required]
    [MaxLength(DbEntity.ClinicianCredential.MaxLengthValues.ContentType)]
    [AutoTrim]
    public string ContentType { get; set; } = string.Empty;

    [Required]
    [MinLength(1)]
    [MaxLength(MaxBytes)]
    public byte[] Content { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
