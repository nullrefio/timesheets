using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;

/// <summary>One line of a timesheet's approval history. History is append-only.</summary>
[ReadOnly(true)]
public class ApprovalEventModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ApprovalEventId { get; internal set; }

    [Required]
    [EnumDataType(typeof(ApprovalEventTypeConstants))]
    public ApprovalEventTypeConstants EventType { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime OccurredUtc { get; internal set; }

    [Required]
    [MaxLength(DbEntity.ApprovalEvent.MaxLengthValues.ActorName)]
    public string ActorName { get; internal set; } = string.Empty;

    /// <summary>True when the decision came through the emailed link rather than a signed-in session.</summary>
    [Required]
    public bool ViaApprovalLink { get; internal set; }

    [MaxLength(DbEntity.ApprovalEvent.MaxLengthValues.Reason)]
    public string? Reason { get; internal set; }

    /// <summary>The correction entry this event is about, if any.</summary>
    public Guid? ShiftEntryId { get; internal set; }

    /// <summary>The expense correction this event is about, if any.</summary>
    public Guid? ExpenseId { get; internal set; }
}

/// <summary>A rejection. The reason is mandatory: the clinician has to know what to fix.</summary>
public class RejectModel : IValidatableObject, IModel
{
    [Required]
    [MinLength(3)]
    [MaxLength(DbEntity.ApprovalEvent.MaxLengthValues.Reason)]
    [AutoTrim]
    public string Reason { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>Approve several submitted timesheets at once. Each is still decided, signed and recorded on its own.</summary>
public class ApproveManyModel : IValidatableObject, IModel
{
    [Required]
    [MinLength(1)]
    [MaxLength(50)]
    public List<Guid> TimesheetIds { get; set; } = [];

    [MaxLength(DbEntity.TimesheetAttestation.MaxLengthValues.TypedName)]
    [AutoTrim]
    public string? FullName { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>What happened to each timesheet of a bulk approval. One that could not be approved does not stop the others.</summary>
[ReadOnly(true)]
public class ApproveManyResultModel : AbstractValidatableModel, IModel
{
    [Required]
    public List<Guid> Approved { get; internal set; } = [];

    [Required]
    public List<ApproveFailureModel> Failed { get; internal set; } = [];
}

[ReadOnly(true)]
public class ApproveFailureModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid TimesheetId { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string Message { get; internal set; } = string.Empty;
}
