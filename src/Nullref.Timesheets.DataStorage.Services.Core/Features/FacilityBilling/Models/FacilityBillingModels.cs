using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Models;

/// <summary>One person at a facility who is sent its invoices.</summary>
[ReadOnly(true)]
public class FacilityBillingContactModel : AbstractValidatableModel, IModel
{
    [Required]
    [MaxLength(DbEntity.FacilityBillingContact.MaxLengthValues.Name)]
    public string Name { get; internal set; } = string.Empty;

    [Required]
    [MaxLength(DbEntity.FacilityBillingContact.MaxLengthValues.Email)]
    public string Email { get; internal set; } = string.Empty;

    /// <summary>True copies the contact on the email to the main contact; false sends them an email of their own.</summary>
    [Required]
    public bool IsCc { get; internal set; }
}

/// <summary>Who is sent a facility's invoices, and whether it is reminded about unpaid ones.</summary>
[ReadOnly(true)]
public class FacilityBillingModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string FacilityName { get; internal set; } = string.Empty;

    /// <summary>The main contact: the email is written to them.</summary>
    [MaxLength(DbEntity.Facility.MaxLengthValues.BillingContactName)]
    public string? PrimaryName { get; internal set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.BillingContactEmail)]
    public string? PrimaryEmail { get; internal set; }

    /// <summary>Reminders three days before an invoice is due, on the day, and seven and fourteen days after.</summary>
    [Required]
    public bool InvoiceReminders { get; internal set; }

    [Required]
    public List<FacilityBillingContactModel> Contacts { get; internal set; } = [];
}

public class SaveFacilityBillingContactModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.FacilityBillingContact.MaxLengthValues.Name)]
    [AutoTrim]
    public string Name { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.FacilityBillingContact.MaxLengthValues.Email)]
    [AutoTrim]
    public string Email { get; set; } = string.Empty;

    public bool IsCc { get; set; } = true;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>The whole billing setup of a facility, saved at once.</summary>
public class SaveFacilityBillingModel : IValidatableObject, IModel
{
    public const int MaxContacts = 10;

    [MaxLength(DbEntity.Facility.MaxLengthValues.BillingContactName)]
    [AutoTrim]
    public string? PrimaryName { get; set; }

    [EmailAddress]
    [MaxLength(DbEntity.Facility.MaxLengthValues.BillingContactEmail)]
    [AutoTrim]
    public string? PrimaryEmail { get; set; }

    public bool InvoiceReminders { get; set; } = true;

    [Required]
    public List<SaveFacilityBillingContactModel> Contacts { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (Contacts.Count > MaxContacts)
            yield return new ValidationResult($"A facility can have at most {MaxContacts} extra billing contacts.", [nameof(Contacts)]);

        var emails = Contacts.Select(x => x.Email.Trim().ToLowerInvariant()).Append(PrimaryEmail?.Trim().ToLowerInvariant() ?? string.Empty).Where(x => x.Length > 0).ToList();
        if (emails.Distinct().Count() != emails.Count)
            yield return new ValidationResult("Each email address can be listed once.", [nameof(Contacts)]);
    }
}
