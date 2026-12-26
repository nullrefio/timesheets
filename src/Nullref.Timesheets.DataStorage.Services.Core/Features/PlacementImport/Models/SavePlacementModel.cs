using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PlacementImport.Models;

/// <summary>
/// One placement reported by another platform (HireHub or another platform): who, where and when. It carries no rates and no overtime rule;
/// staff complete those on the draft assignment it creates.
/// </summary>
public class SavePlacementModel : IValidatableObject, IModel
{
    /// <summary>The sending platform, e.g. <c>HireHub</c>. Together with <see cref="Reference"/> it identifies the placement.</summary>
    [Required]
    [MaxLength(DbEntity.Assignment.MaxLengthValues.ExternalSource)]
    [AutoTrim]
    public string Source { get; set; } = string.Empty;

    /// <summary>The sender's own id for the placement (HireHub: the application's external id).</summary>
    [Required]
    [MaxLength(DbEntity.Assignment.MaxLengthValues.ExternalReference)]
    [AutoTrim]
    public string Reference { get; set; } = string.Empty;

    /// <summary>Matches a clinician that staff have already set up here, ignoring case.</summary>
    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Email)]
    [AutoTrim]
    public string ClinicianEmail { get; set; } = string.Empty;

    /// <summary>The sender's id for the facility, matched against the facility's external reference under the same <see cref="Source"/>.</summary>
    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.ExternalReference)]
    [AutoTrim]
    public string FacilityReference { get; set; } = string.Empty;

    [Required]
    [LocalDateRange]
    public LocalDate StartDate { get; set; }

    /// <summary>Last day of the placement, inclusive.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate EndDate { get; set; }

    /// <summary>Role or specialty, shown on the invoice.</summary>
    [MaxLength(DbEntity.Assignment.MaxLengthValues.Title)]
    [AutoTrim]
    public string? Title { get; set; }

    /// <summary>
    /// The shift as the sender describes it ("7a-7p", "Nights 19:00-07:30"). When it can be read it becomes a shift pattern on the new
    /// assignment, so the clinician starts with a chip for it in the week grid. Text that cannot be read is ignored.
    /// </summary>
    [MaxLength(100)]
    [AutoTrim]
    public string? ShiftText { get; set; }

    /// <summary>True when the placement was cancelled at the sender.</summary>
    public bool Cancelled { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (EndDate < StartDate)
            yield return new ValidationResult("The end date is before the start date.", [nameof(EndDate)]);
    }
}
