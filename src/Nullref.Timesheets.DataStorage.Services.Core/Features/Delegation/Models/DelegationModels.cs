using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Delegation.Models;

/// <summary>An approver's out-of-office hand-over: who covers, where, and for which dates (both inclusive).</summary>
[ReadOnly(true)]
public class DelegationModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid DelegationId { get; internal set; }

    [Required]
    public Guid FromUserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    public string FromName { get; internal set; } = string.Empty;

    [Required]
    public Guid ToUserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    public string ToName { get; internal set; } = string.Empty;

    /// <summary>Null: every facility the approver is linked to.</summary>
    public Guid? FacilityId { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string? FacilityName { get; internal set; }

    [Required]
    public LocalDate StartDate { get; internal set; }

    [Required]
    public LocalDate EndDate { get; internal set; }

    /// <summary>True today: the window includes today's date.</summary>
    [Required]
    public bool IsInEffect { get; internal set; }

    /// <summary>True when the caller is the one who is away (and so may remove it).</summary>
    [Required]
    public bool IsMine { get; internal set; }
}

/// <summary>An approver someone can hand over to.</summary>
[ReadOnly(true)]
public class DelegateCandidateModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid AppUserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    public string DisplayName { get; internal set; } = string.Empty;
}

public class CreateDelegationModel : IValidatableObject, IModel
{
    /// <summary>An active account with the Approver role, other than yours.</summary>
    [Required]
    public Guid ToUserId { get; set; }

    /// <summary>One of your facilities, or empty for all of them.</summary>
    public Guid? FacilityId { get; set; }

    [Required]
    [LocalDateRange]
    public LocalDate StartDate { get; set; }

    [Required]
    [LocalDateRange]
    public LocalDate EndDate { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (EndDate < StartDate)
            yield return new ValidationResult("The last day cannot be before the first day.", [nameof(EndDate)]);
        else if (Period.Between(StartDate, EndDate, PeriodUnits.Days).Days > MaxDays)
            yield return new ValidationResult($"A hand-over can last at most {MaxDays} days. Set another one when it ends.", [nameof(EndDate)]);
    }

    public const int MaxDays = 90;
}
