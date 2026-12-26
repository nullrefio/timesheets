using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;

/// <summary>Asks for a password-reset link. The answer never says whether the address has an account.</summary>
public class RequestPasswordResetModel : IValidatableObject, IModel
{
    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    [AutoTrim]
    public string Email { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>Asks for a one-time sign-in link by email. The answer never says whether the address has an account.</summary>
public class RequestSignInLinkModel : IValidatableObject, IModel
{
    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    [AutoTrim]
    public string Email { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>The new password, chosen with a reset link.</summary>
public class ResetPasswordModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string NewPassword { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        var problem = PasswordPolicy.Validate(NewPassword);
        if (problem is not null)
            yield return new ValidationResult(problem, [nameof(NewPassword)]);
    }
}

/// <summary>The first password, chosen when accepting an invitation.</summary>
public class AcceptInviteModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string Password { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        var problem = PasswordPolicy.Validate(Password);
        if (problem is not null)
            yield return new ValidationResult(problem, [nameof(Password)]);
    }
}

/// <summary>Who a one-time token is for, so its page can greet them. Reached only by someone holding the token.</summary>
[ReadOnly(true)]
public class AccountTokenInfoModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    public string DisplayName { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    public string Email { get; internal set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(UserRoleConstants))]
    public UserRoleConstants Role { get; internal set; }
}

/// <summary>What the signed-in person may change about themselves.</summary>
public class UpdateProfileModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.DisplayName)]
    [AutoTrim]
    public string DisplayName { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (string.IsNullOrWhiteSpace(DisplayName))
            yield return new ValidationResult("Enter your name.", [nameof(DisplayName)]);
    }
}
