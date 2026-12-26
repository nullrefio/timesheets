using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>A facility holiday: shifts starting on this local date earn the higher of class rate and holiday rate.</summary>
[ReadOnly(true)]
public class HolidayModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid HolidayId { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate Date { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Holiday.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;
}

public class SaveHolidayModel : IValidatableObject, IModel
{
    [Required]
    [LocalDateRange]
    public LocalDate Date { get; set; }

    [Required]
    [MaxLength(DbEntity.Holiday.MaxLengthValues.Name)]
    [AutoTrim]
    public string Name { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
