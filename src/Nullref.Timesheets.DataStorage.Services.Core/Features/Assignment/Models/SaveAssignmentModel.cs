using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Models;

public class SaveAssignmentModel : IValidatableObject, IModel
{
    [Required]
    public Guid ClinicianId { get; set; }

    [Required]
    public Guid FacilityId { get; set; }

    [Required]
    [LocalDateRange]
    public LocalDate StartDate { get; set; }

    [Required]
    [LocalDateRange]
    public LocalDate EndDate { get; set; }

    [Required]
    [EnumDataType(typeof(OvertimeRuleConstants))]
    public OvertimeRuleConstants OvertimeRule { get; set; } = OvertimeRuleConstants.None;

    /// <summary>Why the rule was chosen. Required when the rule of an existing assignment changes; recorded in its history.</summary>
    [MaxLength(DbEntity.AssignmentRuleChange.MaxLengthValues.Reason)]
    [AutoTrim]
    public string? OvertimeRuleReason { get; set; }

    /// <summary>The first day of the 14-day period, for the 8/80 rule. It must be the first day of a facility week.</summary>
    [LocalDateRange]
    public LocalDate? PeriodAnchorDate { get; set; }

    [Required]
    [EnumDataType(typeof(AssignmentStatusConstants))]
    public AssignmentStatusConstants Status { get; set; } = AssignmentStatusConstants.Draft;

    [MaxLength(DbEntity.Assignment.MaxLengthValues.Title)]
    [AutoTrim]
    public string? Title { get; set; }

    [MaxLength(DbEntity.Assignment.MaxLengthValues.ExternalSource)]
    [AutoTrim]
    public string? ExternalSource { get; set; }

    [MaxLength(DbEntity.Assignment.MaxLengthValues.ExternalReference)]
    [AutoTrim]
    public string? ExternalReference { get; set; }

    [MaxLength(DbEntity.Assignment.MaxLengthValues.Notes)]
    [AutoTrim]
    public string? Notes { get; set; }

    /// <summary>The staff member who owns the relationship (an Admin or Account manager). Optional.</summary>
    public Guid? AccountManagerUserId { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (EndDate < StartDate)
            yield return new ValidationResult("The end date is before the start date.", [nameof(EndDate)]);

        if (OvertimeRule == OvertimeRuleConstants.Unknown)
            yield return new ValidationResult("Choose an overtime rule.", [nameof(OvertimeRule)]);

        if (OvertimeRule != OvertimeRuleConstants.Unknown && Nullref.Timesheets.Infrastructure.PayEngine.OvertimeRules.NeedsPeriodAnchor(OvertimeRule) && PeriodAnchorDate is null)
            yield return new ValidationResult("Enter the date the 14-day period starts.", [nameof(PeriodAnchorDate)]);

        if (Status == AssignmentStatusConstants.Unknown)
            yield return new ValidationResult("Choose a status.", [nameof(Status)]);
    }
}

/// <summary>One page of the assignment list, newest start first, with optional filters. Leave a filter null to not filter on it.</summary>
public class AssignmentFilterModel : PagingCriteriaModel, IValidatableObject, IModel
{
    public Guid? FacilityId { get; set; }
    public Guid? ClinicianId { get; set; }

    [EnumDataType(typeof(AssignmentStatusConstants))]
    public AssignmentStatusConstants? Status { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
