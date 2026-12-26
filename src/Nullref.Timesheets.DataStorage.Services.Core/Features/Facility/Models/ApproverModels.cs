using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;

/// <summary>An account allowed to approve timesheets for a facility.</summary>
[ReadOnly(true)]
public class FacilityApproverModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid AppUserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    public string DisplayName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    public string Email { get; internal set; } = string.Empty;

    [Required]
    public bool IsActive { get; internal set; }

    /// <summary>A backup is asked only after the primary approvers have not answered for a few days.</summary>
    [Required]
    public bool IsBackup { get; internal set; }
}

public class AddFacilityApproverModel : IValidatableObject, IModel
{
    /// <summary>An existing account with the Approver role.</summary>
    [Required]
    public Guid AppUserId { get; set; }

    /// <summary>Add as a backup (asked after the primaries have not answered). Adding someone already linked changes their rank.</summary>
    public bool IsBackup { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
