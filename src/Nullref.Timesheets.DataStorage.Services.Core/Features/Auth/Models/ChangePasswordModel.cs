using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;

public class ChangePasswordModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string CurrentPassword { get; set; } = string.Empty;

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
