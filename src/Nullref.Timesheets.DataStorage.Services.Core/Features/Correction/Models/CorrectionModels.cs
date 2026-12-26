using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Correction.Models;

/// <summary>
/// Asks to change approved time (PLAN.md D7). Approved entries are never edited; this adds a new entry that
/// replaces the one named by <see cref="AdjustsEntryId"/>, or, with no id, adds time that was missed.
/// </summary>
public class RequestCorrectionModel : IValidatableObject, IModel
{
    /// <summary>The approved entry this replaces. Null adds a shift that was left off.</summary>
    public Guid? AdjustsEntryId { get; set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime Start { get; set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime End { get; set; }

    [Range(0, 720)]
    public int UnpaidBreakMinutes { get; set; }

    [Required]
    [EnumDataType(typeof(ShiftTypeConstants))]
    public ShiftTypeConstants ShiftType { get; set; } = ShiftTypeConstants.Regular;

    [MaxLength(DbEntity.ShiftEntry.MaxLengthValues.Unit)]
    [AutoTrim]
    public string? Unit { get; set; }

    [MaxLength(DbEntity.ShiftEntry.MaxLengthValues.Note)]
    [AutoTrim]
    public string? Note { get; set; }

    /// <summary>Why the change is needed. Shown to the approver.</summary>
    [Required]
    [MinLength(3)]
    [MaxLength(DbEntity.ShiftEntry.MaxLengthValues.AdjustmentReason)]
    [AutoTrim]
    public string Reason { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (End <= Start)
            yield return new ValidationResult("The shift must end after it starts.", [nameof(End)]);

        if (ShiftType == ShiftTypeConstants.Unknown)
            yield return new ValidationResult("Choose a shift type.", [nameof(ShiftType)]);
    }
}

/// <summary>Asks to remove an approved entry altogether.</summary>
public class RequestVoidModel : IValidatableObject, IModel
{
    [Required]
    public Guid AdjustsEntryId { get; set; }

    [Required]
    [MinLength(3)]
    [MaxLength(DbEntity.ShiftEntry.MaxLengthValues.AdjustmentReason)]
    [AutoTrim]
    public string Reason { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
