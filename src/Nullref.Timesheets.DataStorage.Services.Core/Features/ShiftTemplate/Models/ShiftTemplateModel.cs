using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Models;

/// <summary>A named shift pattern on an assignment, used to fill rows in the week grid. Times are facility-local.</summary>
[ReadOnly(true)]
public class ShiftTemplateModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ShiftTemplateId { get; internal set; }

    [Required]
    public Guid AssignmentId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ShiftTemplate.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    /// <summary>Local start, minutes after midnight.</summary>
    [Required]
    public int StartMinute { get; internal set; }

    /// <summary>Wall-clock length in minutes. The end is the start plus this, so a night shift ends the next day.</summary>
    [Required]
    public int DurationMinutes { get; internal set; }

    [Required]
    public int UnpaidBreakMinutes { get; internal set; }

    [Required]
    [EnumDataType(typeof(ShiftTypeConstants))]
    public ShiftTypeConstants ShiftType { get; internal set; }

    [MaxLength(DbEntity.ShiftTemplate.MaxLengthValues.Unit)]
    public string? Unit { get; internal set; }
}

public class SaveShiftTemplateModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.ShiftTemplate.MaxLengthValues.Name)]
    [AutoTrim]
    public string Name { get; set; } = string.Empty;

    [Range(0, 1439)]
    public int StartMinute { get; set; }

    [Range(1, 1440)]
    public int DurationMinutes { get; set; } = 480;

    [Range(0, 720)]
    public int UnpaidBreakMinutes { get; set; }

    [Required]
    [EnumDataType(typeof(ShiftTypeConstants))]
    public ShiftTypeConstants ShiftType { get; set; } = ShiftTypeConstants.Regular;

    [MaxLength(DbEntity.ShiftTemplate.MaxLengthValues.Unit)]
    [AutoTrim]
    public string? Unit { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(Name))
            yield return new ValidationResult("Give the shift a name.", [nameof(Name)]);

        if (UnpaidBreakMinutes >= DurationMinutes)
            yield return new ValidationResult("The unpaid break must be shorter than the shift.", [nameof(UnpaidBreakMinutes)]);

        if (ShiftType == ShiftTypeConstants.Unknown)
            yield return new ValidationResult("Choose a shift type.", [nameof(ShiftType)]);
    }
}
