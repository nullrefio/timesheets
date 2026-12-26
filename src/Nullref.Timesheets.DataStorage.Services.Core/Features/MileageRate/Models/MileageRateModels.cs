using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Models;

/// <summary>A per-mile rate and the date it takes effect.</summary>
[ReadOnly(true)]
public class MileageRateModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid MileageRateId { get; internal set; }

    [Required]
    [EnumDataType(typeof(MileageRateScopeConstants))]
    public MileageRateScopeConstants Scope { get; internal set; }

    public Guid? FacilityId { get; internal set; }

    public string? FacilityName { get; internal set; }

    public Guid? AssignmentId { get; internal set; }

    /// <summary>"Clinician name, facility name" for an assignment-scope row.</summary>
    public string? AssignmentLabel { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate EffectiveFrom { get; internal set; }

    /// <summary>Cents per mile; 72.5 is 72.5 cents.</summary>
    [Required]
    public decimal CentsPerMile { get; internal set; }
}

public class SaveMileageRateModel : IValidatableObject, IModel
{
    [Required]
    [EnumDataType(typeof(MileageRateScopeConstants))]
    public MileageRateScopeConstants Scope { get; set; } = MileageRateScopeConstants.Default;

    /// <summary>The facility billed at this rate (Facility scope only).</summary>
    public Guid? FacilityId { get; set; }

    /// <summary>The assignment paid at this rate (Assignment scope only).</summary>
    public Guid? AssignmentId { get; set; }

    [Required]
    [LocalDateRange]
    public LocalDate EffectiveFrom { get; set; }

    [Range(0.1, 500)]
    public decimal CentsPerMile { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Scope == MileageRateScopeConstants.Unknown)
            yield return new ValidationResult("Choose whose rate this is.", [nameof(Scope)]);

        if (Scope == MileageRateScopeConstants.Facility && FacilityId is null)
            yield return new ValidationResult("Choose the facility.", [nameof(FacilityId)]);

        if (Scope == MileageRateScopeConstants.Assignment && AssignmentId is null)
            yield return new ValidationResult("Choose the assignment.", [nameof(AssignmentId)]);

        if (Scope != MileageRateScopeConstants.Facility && FacilityId is not null)
            yield return new ValidationResult("Only a facility rate names a facility.", [nameof(FacilityId)]);

        if (Scope != MileageRateScopeConstants.Assignment && AssignmentId is not null)
            yield return new ValidationResult("Only an assignment rate names an assignment.", [nameof(AssignmentId)]);

        if (decimal.Round(CentsPerMile, 3) != CentsPerMile)
            yield return new ValidationResult("A rate has at most three decimal places (in cents).", [nameof(CentsPerMile)]);
    }
}
