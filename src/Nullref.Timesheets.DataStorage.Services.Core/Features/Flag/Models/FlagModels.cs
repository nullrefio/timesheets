using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Models;

/// <summary>Something unusual about a timesheet that an approver or staff member should look at. A flag never stops anything.</summary>
[ReadOnly(true)]
public class TimesheetFlagModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid FlagId { get; internal set; }

    [Required]
    [EnumDataType(typeof(TimesheetFlagKindConstants))]
    public TimesheetFlagKindConstants Kind { get; internal set; }

    [Required]
    [EnumDataType(typeof(FlagSeverityConstants))]
    public FlagSeverityConstants Severity { get; internal set; }

    [Required]
    [MaxLength(DbEntity.TimesheetFlag.MaxLengthValues.Message)]
    public string Message { get; internal set; } = string.Empty;

    /// <summary>The shift it is about, if any, so the page can point at the row.</summary>
    public Guid? ShiftEntryId { get; internal set; }

    public Guid? ExpenseId { get; internal set; }

    [Required]
    public bool IsAcknowledged { get; internal set; }

    [MaxLength(DbEntity.TimesheetFlag.MaxLengthValues.AcknowledgedByName)]
    public string? AcknowledgedByName { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? AcknowledgedUtc { get; internal set; }

    [MaxLength(DbEntity.TimesheetFlag.MaxLengthValues.Note)]
    public string? Note { get; internal set; }
}

/// <summary>"I looked at this": who and when are recorded; the note says why it is fine.</summary>
public class SaveFlagAcknowledgementModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.TimesheetFlag.MaxLengthValues.Note)]
    [AutoTrim]
    public string? Note { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
