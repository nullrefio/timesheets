using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseRule.Models;

/// <summary>One expense type's limits at a facility. A blank limit means none (and the default $75 receipt threshold).</summary>
[ReadOnly(true)]
public class ExpensePolicyModel : AbstractValidatableModel, IModel
{
    [Required]
    [EnumDataType(typeof(ExpenseTypeConstants))]
    public ExpenseTypeConstants ExpenseType { get; internal set; }

    public decimal? MaxPerItem { get; internal set; }

    public decimal? MaxPerDay { get; internal set; }

    public decimal? ReceiptRequiredOver { get; internal set; }
}

/// <summary>A facility's expense rules: the markup on what it is billed, and its per-type limits.</summary>
[ReadOnly(true)]
public class ExpenseRulesModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid FacilityId { get; internal set; }

    /// <summary>Percent added to a billable expense (other than mileage) when the facility is billed.</summary>
    [Required]
    public decimal ExpenseMarkupPercent { get; internal set; }

    /// <summary>The receipt threshold when a type has no policy of its own.</summary>
    [Required]
    public decimal DefaultReceiptRequiredOver { get; internal set; }

    [Required]
    public List<ExpensePolicyModel> Policies { get; internal set; } = [];
}

public class SaveExpensePolicyModel : IValidatableObject, IModel
{
    [Required]
    [EnumDataType(typeof(ExpenseTypeConstants))]
    public ExpenseTypeConstants ExpenseType { get; set; } = ExpenseTypeConstants.Other;

    [Range(0.01, 100000)]
    public decimal? MaxPerItem { get; set; }

    [Range(0.01, 100000)]
    public decimal? MaxPerDay { get; set; }

    [Range(0, 100000)]
    public decimal? ReceiptRequiredOver { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (ExpenseType is ExpenseTypeConstants.Unknown or ExpenseTypeConstants.Mileage)
            yield return new ValidationResult("Mileage is priced by the mileage rate and has no limits here; choose another type.", [nameof(ExpenseType)]);

        foreach (var (name, value) in new[] { (nameof(MaxPerItem), MaxPerItem), (nameof(MaxPerDay), MaxPerDay), (nameof(ReceiptRequiredOver), ReceiptRequiredOver) })
        {
            if (value is { } v && decimal.Round(v, 2) != v)
                yield return new ValidationResult("An amount has at most two decimal places.", [name]);
        }

        if (MaxPerItem is { } item && MaxPerDay is { } day && day < item)
            yield return new ValidationResult("The daily limit cannot be less than the per-item limit.", [nameof(MaxPerDay)]);
    }
}

/// <summary>Replaces a facility's expense rules.</summary>
public class SaveExpenseRulesModel : IValidatableObject, IModel
{
    [Range(0, 100)]
    public decimal ExpenseMarkupPercent { get; set; }

    [Required]
    [MaxLength(10)]
    public List<SaveExpensePolicyModel> Policies { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (decimal.Round(ExpenseMarkupPercent, 2) != ExpenseMarkupPercent)
            yield return new ValidationResult("A markup has at most two decimal places.", [nameof(ExpenseMarkupPercent)]);

        if (Policies.GroupBy(x => x.ExpenseType).Any(g => g.Count() > 1))
            yield return new ValidationResult("Each expense type can appear once.", [nameof(Policies)]);
    }
}
