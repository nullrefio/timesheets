using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.User.Models;

[ReadOnly(true)]
public class UserModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.AppUser.Id))]
    public Guid UserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    [Sortable]
    public string Email { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    [Sortable(IsDefault = true)]
    public string DisplayName { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(UserRoleConstants))]
    [Sortable]
    public UserRoleConstants Role { get; internal set; }

    [Required]
    public bool IsActive { get; internal set; }

    /// <summary>Invited (no password yet), Active, Locked or Deactivated.</summary>
    [Required]
    [EnumDataType(typeof(UserStatusConstants))]
    public UserStatusConstants Status { get; internal set; }

    [LocalDateTimeRange]
    [Sortable(MappedField = nameof(DbEntity.AppUser.LastLoginTimestamp))]
    public LocalDateTime? LastLoginUtc { get; internal set; }

    /// <summary>When a locked account opens again; null unless <see cref="Status"/> is Locked.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? LockedUntilUtc { get; internal set; }

    /// <summary>For an Approver: the facilities the account approves for.</summary>
    [Required]
    public List<Guid> FacilityIds { get; internal set; } = [];
}

/// <summary>One page of accounts. Status is worked out from the account, so it filters but does not sort.</summary>
public class UserQueryModel : PagingCriteriaModel, IValidatableObject, IModel
{
    [EnumDataType(typeof(UserStatusConstants))]
    public UserStatusConstants? Status { get; set; }

    [EnumDataType(typeof(UserRoleConstants))]
    public UserRoleConstants? Role { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

public class CreateUserModel : IValidatableObject, IModel
{
    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    [AutoTrim]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    [AutoTrim]
    public string DisplayName { get; set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(UserRoleConstants))]
    public UserRoleConstants Role { get; set; }

    /// <summary>
    /// The initial password, set by the Admin. Leave it out to create the account with no password and invite the person to choose one
    /// (see <see cref="SendInvite"/>). When both are given the password wins and no invitation is sent.
    /// </summary>
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string? Password { get; set; }

    /// <summary>Email an invitation (a link to choose a password, good for seven days). Used when no <see cref="Password"/> is given.</summary>
    public bool SendInvite { get; set; } = true;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Role == UserRoleConstants.Unknown)
            yield return new ValidationResult("Choose a role.", [nameof(Role)]);

        if (string.IsNullOrEmpty(Password))
        {
            if (!SendInvite)
                yield return new ValidationResult("Give a password, or send an invitation so the person can choose one.", [nameof(Password)]);
        }
        else
        {
            var problem = PasswordPolicy.Validate(Password);
            if (problem is not null)
                yield return new ValidationResult(problem, [nameof(Password)]);
        }
    }
}

public class UpdateUserModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    [AutoTrim]
    public string DisplayName { get; set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(UserRoleConstants))]
    public UserRoleConstants Role { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>Set to replace the password (an Admin reset). Leave null to keep it.</summary>
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string? NewPassword { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Role == UserRoleConstants.Unknown)
            yield return new ValidationResult("Choose a role.", [nameof(Role)]);

        if (NewPassword is not null)
        {
            var problem = PasswordPolicy.Validate(NewPassword);
            if (problem is not null)
                yield return new ValidationResult(problem, [nameof(NewPassword)]);
        }
    }
}
