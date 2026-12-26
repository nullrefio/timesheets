using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Models;

[ReadOnly(true)]
public class ClinicianModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ClinicianId { get; internal set; }

    /// <summary>The sign-in account, when the clinician has one.</summary>
    public Guid? AppUserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.FirstName)]
    public string FirstName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.LastName)]
    public string LastName { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Email)]
    public string? Email { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Phone)]
    public string? Phone { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Npi)]
    public string? Npi { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.PayrollFileNumber)]
    public string? PayrollFileNumber { get; internal set; }

    [Required]
    [EnumDataType(typeof(WorkerTypeConstants))]
    public WorkerTypeConstants WorkerType { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FirstName} {LastName}";
}

public class SaveClinicianModel : IValidatableObject, IModel
{
    /// <summary>Link to an existing account with the Clinician role. Optional.</summary>
    public Guid? AppUserId { get; set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.FirstName)]
    [AutoTrim]
    public string FirstName { get; set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.LastName)]
    [AutoTrim]
    public string LastName { get; set; } = string.Empty;

    [EmailAddress]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Email)]
    [AutoTrim]
    public string? Email { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Phone)]
    [AutoTrim]
    public string? Phone { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Npi)]
    [AutoTrim]
    public string? Npi { get; set; }

    /// <summary>The employee's number in the payroll provider (ADP "File #"). Unique among clinicians.</summary>
    [MaxLength(DbEntity.Clinician.MaxLengthValues.PayrollFileNumber)]
    [AutoTrim]
    public string? PayrollFileNumber { get; set; }

    [Required]
    [EnumDataType(typeof(WorkerTypeConstants))]
    public WorkerTypeConstants WorkerType { get; set; } = WorkerTypeConstants.W2;

    public bool IsActive { get; set; } = true;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (WorkerType == WorkerTypeConstants.Unknown)
            yield return new ValidationResult("Choose W-2 or 1099.", [nameof(WorkerType)]);

        if (!string.IsNullOrEmpty(Npi) && (Npi.Length != 10 || !Npi.All(char.IsDigit)))
            yield return new ValidationResult("An NPI is ten digits.", [nameof(Npi)]);
    }
}
