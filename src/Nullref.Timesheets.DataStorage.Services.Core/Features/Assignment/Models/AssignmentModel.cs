using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Models;

/// <summary>A clinician working at a facility between two dates, under one overtime rule.</summary>
[ReadOnly(true)]
public class AssignmentModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.Assignment.Id))]
    public Guid AssignmentId { get; internal set; }

    [Required]
    public Guid ClinicianId { get; internal set; }

    [Required]
    [MaxLength(ModelMaxLengthValues.PersonName)]
    [Sortable(MappedField = "Clinician.LastName")]
    public string ClinicianName { get; internal set; } = string.Empty;

    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string FacilityName { get; internal set; } = string.Empty;

    [Required]
    [LocalDateRange]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    public LocalDate StartDate { get; internal set; }

    [Required]
    [LocalDateRange]
    public LocalDate EndDate { get; internal set; }

    [Required]
    [EnumDataType(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants OvertimeRule { get; internal set; }

    /// <summary>The first day of the 14-day period, for the 8/80 rule; otherwise null.</summary>
    public LocalDate? PeriodAnchorDate { get; internal set; }

    [Required]
    [EnumDataType(typeof(AssignmentStatusConstants))]
    public AssignmentStatusConstants Status { get; internal set; }

    [MaxLength(DbEntity.Assignment.MaxLengthValues.Title)]
    public string? Title { get; internal set; }

    [MaxLength(DbEntity.Assignment.MaxLengthValues.ExternalSource)]
    public string? ExternalSource { get; internal set; }

    /// <summary>The staff member who owns the relationship. Null when nobody is assigned.</summary>
    public Guid? AccountManagerUserId { get; internal set; }

    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    public string? AccountManagerName { get; internal set; }

    [MaxLength(DbEntity.Assignment.MaxLengthValues.ExternalReference)]
    public string? ExternalReference { get; internal set; }

    [MaxLength(DbEntity.Assignment.MaxLengthValues.Notes)]
    public string? Notes { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{ClinicianName} @ {FacilityName}";
}

/// <summary>One time an assignment's overtime rule was set or changed.</summary>
[ReadOnly(true)]
public class AssignmentRuleChangeModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants FromRule { get; internal set; }

    [Required]
    [EnumDataType(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants ToRule { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AssignmentRuleChange.MaxLengthValues.Reason)]
    public string Reason { get; internal set; } = string.Empty;

    [MaxLength(DbEntity.AssignmentRuleChange.MaxLengthValues.ActorName)]
    public string? ChangedByName { get; internal set; }

    [Required]
    public LocalDateTime ChangedUtc { get; internal set; }
}

/// <summary>A staff member an assignment can be given to as account manager.</summary>
[ReadOnly(true)]
public class AssignmentAccountManagerModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid UserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    public string Name { get; internal set; } = string.Empty;
}
