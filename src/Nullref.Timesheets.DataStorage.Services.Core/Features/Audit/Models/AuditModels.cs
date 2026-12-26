using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Models;

/// <summary>One field that changed in an audit entry: what it was and what it became.</summary>
[ReadOnly(true)]
public class AuditChangeModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(100)]
    public string Field { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.AuditEvent.MaxLengthValues.Summary)]
    public string? Before { get; internal set; }

    [MaxLength(DbEntity.AuditEvent.MaxLengthValues.Summary)]
    public string? After { get; internal set; }
}

/// <summary>One entry of the audit trail: who did what, to what, when, from where, and for an edit what it was before and after.</summary>
[ReadOnly(true)]
public class AuditEntryModel : AbstractValidatableModel, IModel
{
    /// <summary>Unique across the whole trail: the source and the row id.</summary>
    [Required]
    [MaxLength(60)]
    public string EntryId { get; internal set; } = string.Empty;

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime OccurredUtc { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AuditEvent.MaxLengthValues.ActorName)]
    public string ActorName { get; internal set; } = string.Empty;

    /// <summary>The actor's role when the entry was written. Null where the source table does not keep one (approvals from an emailed link, the system).</summary>
    [EnumDataType(typeof(UserRoleConstants))]
    public UserRoleConstants? ActorRole { get; internal set; }

    [MaxLength(DbEntity.AuditEvent.MaxLengthValues.IpAddress)]
    public string? IpAddress { get; internal set; }

    [Required]
    [EnumDataType(typeof(AuditSourceConstants))]
    public AuditSourceConstants Source { get; internal set; }

    [Required]
    [EnumDataType(typeof(AuditEntityKindConstants))]
    public AuditEntityKindConstants EntityKind { get; internal set; }

    [Required]
    public Guid EntityId { get; internal set; }

    /// <summary>A short name for what happened ("Approved", "Rate card changed").</summary>
    [Required]
    [MaxLength(100)]
    public string Action { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(2100)]
    public string Summary { get; internal set; } = string.Empty;

    /// <summary>The fields that changed, for an edit. Empty for an event that is not an edit.</summary>
    [Required]
    public List<AuditChangeModel> Changes { get; internal set; } = [];
}

/// <summary>One page of the audit trail, newest first. Search matches the actor's name and the summary.</summary>
public class AuditQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    /// <summary>Only entries about this kind of thing. With <see cref="EntityId"/>, the trail of one timesheet, invoice, assignment and so on.</summary>
    [EnumDataType(typeof(AuditEntityKindConstants))]
    public AuditEntityKindConstants? EntityKind { get; set; }

    public Guid? EntityId { get; set; }

    [EnumDataType(typeof(AuditSourceConstants))]
    public AuditSourceConstants? Source { get; set; }

    /// <summary>Only entries on or after this UTC date.</summary>
    [LocalDateRange]
    public LocalDate? From { get; set; }

    /// <summary>Only entries on or before this UTC date.</summary>
    [LocalDateRange]
    public LocalDate? To { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (EntityId is not null && EntityKind is null)
            yield return new ValidationResult("Say which kind of record the id belongs to.", [nameof(EntityKind)]);
        if (From is not null && To is not null && To < From)
            yield return new ValidationResult("The end date is before the start date.", [nameof(To)]);
    }
}

/// <summary>The audit trail as a file, for download.</summary>
[ReadOnly(true)]
public class AuditCsvModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(ModelMaxLengthValues.Label)]
    public string FileName { get; internal set; } = string.Empty;

    [Required]
    public byte[] Content { get; internal set; } = [];

    /// <summary>True when more entries matched than the file holds; narrow the dates to get the rest.</summary>
    [Required]
    public bool Truncated { get; internal set; }
}
