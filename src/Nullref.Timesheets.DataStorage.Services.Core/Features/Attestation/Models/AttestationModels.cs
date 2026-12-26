using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;

/// <summary>One signature on a timesheet, as shown in its history and on the backup PDF.</summary>
[ReadOnly(true)]
public class AttestationModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid AttestationId { get; internal set; }

    [Required]
    [EnumDataType(typeof(AttestationRoleConstants))]
    public AttestationRoleConstants Role { get; internal set; }

    /// <summary>The name that signed.</summary>
    [Required]
    [MaxLength(DbEntity.TimesheetAttestation.MaxLengthValues.TypedName)]
    public string SignerName { get; internal set; } = string.Empty;

    /// <summary>True when the signer typed their name; false when it is their account name, recorded without typing.</summary>
    [Required]
    public bool WasTyped { get; internal set; }

    /// <summary>The wording that was shown when they signed.</summary>
    [Required]
    [MaxLength(DbEntity.TimesheetAttestation.MaxLengthValues.StatementText)]
    public string StatementText { get; internal set; } = string.Empty;

    /// <summary>Which submission of the timesheet this signature belongs to (1 for the first).</summary>
    [Required]
    public int SubmissionNumber { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime AttestedUtc { get; internal set; }

    /// <summary>True when an approver signed from the emailed private link.</summary>
    [Required]
    public bool ViaApprovalLink { get; internal set; }
}

/// <summary>The clinician's certification when submitting a timesheet.</summary>
public class SubmitTimesheetModel : IValidatableObject, IModel
{
    /// <summary>The box next to "I certify these hours and expenses are accurate."</summary>
    [Required]
    public bool Certified { get; set; }

    /// <summary>Full name, typed. It has to match the name on the profile (case and spacing do not matter).</summary>
    [Required]
    [MaxLength(DbEntity.TimesheetAttestation.MaxLengthValues.TypedName)]
    [AutoTrim]
    public string FullName { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (!Certified)
            yield return new ValidationResult("Tick the box to certify the hours and expenses.", [nameof(Certified)]);
        if (string.IsNullOrWhiteSpace(FullName))
            yield return new ValidationResult("Type your full name.", [nameof(FullName)]);
    }
}

/// <summary>An approver's sign-off. The name is required when the facility asks approvers to sign.</summary>
public class ApproveTimesheetModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.TimesheetAttestation.MaxLengthValues.TypedName)]
    [AutoTrim]
    public string? FullName { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>A generated backup PDF, for download or attachment.</summary>
[ReadOnly(true)]
public class TimesheetBackupPdfModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    public byte[] Content { get; internal set; } = [];
}
