using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;

public class LoginModel : IValidatableObject, IModel
{
    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.AppUser.MaxLengthValues.Email)]
    [AutoTrim]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string Password { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
