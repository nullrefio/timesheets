using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;

/// <summary>An event posted by Stripe, as received. The signature is checked against the exact payload.</summary>
public class ReceiveStripeEventModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(1_000_000)]
    public string Payload { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? Signature { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
