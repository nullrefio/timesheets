using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;

/// <summary>One shift on a timesheet. Times are the facility's local wall-clock times.</summary>
[ReadOnly(true)]
public class ShiftEntryModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ShiftEntryId { get; internal set; }

    [Required]
    public Guid TimesheetId { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime Start { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime End { get; internal set; }

    [Required]
    public int UnpaidBreakMinutes { get; internal set; }

    /// <summary>Elapsed minutes on the timeline minus the unpaid break.</summary>
    [Required]
    public int PaidMinutes { get; internal set; }

    [Required]
    [EnumDataType(typeof(ShiftTypeConstants))]
    public ShiftTypeConstants ShiftType { get; internal set; }

    [MaxLength(DbEntity.ShiftEntry.MaxLengthValues.Unit)]
    public string? Unit { get; internal set; }

    [MaxLength(DbEntity.ShiftEntry.MaxLengthValues.Note)]
    public string? Note { get; internal set; }

    /// <summary>The entry this one replaces, when it is a correction (D7).</summary>
    public Guid? AdjustsEntryId { get; internal set; }

    [Required]
    public bool IsVoid { get; internal set; }

    [Required]
    [EnumDataType(typeof(CorrectionStatusConstants))]
    public CorrectionStatusConstants CorrectionStatus { get; internal set; }

    [MaxLength(DbEntity.ShiftEntry.MaxLengthValues.AdjustmentReason)]
    public string? AdjustmentReason { get; internal set; }
}

public class SaveShiftEntryModel : IValidatableObject, IModel
{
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

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (End <= Start)
            yield return new ValidationResult("The shift must end after it starts.", [nameof(End)]);

        if (ShiftType == ShiftTypeConstants.Unknown)
            yield return new ValidationResult("Choose a shift type.", [nameof(ShiftType)]);
    }
}
