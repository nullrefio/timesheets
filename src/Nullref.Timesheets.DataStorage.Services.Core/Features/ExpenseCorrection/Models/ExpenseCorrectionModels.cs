using System.ComponentModel.DataAnnotations;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseCorrection.Models;

/// <summary>
/// Asks to change an approved expense (PLAN.md D7, Step 32). The approved expense is never edited; this adds a new one that replaces it
/// once an approver accepts. It carries every field of a normal expense, which the server prices again.
/// </summary>
public class RequestExpenseCorrectionModel : SaveExpenseModel, IValidatableObject
{
    /// <summary>Why the change is needed. Shown to the approver.</summary>
    [Required]
    [MinLength(3)]
    [MaxLength(DbEntity.Expense.MaxLengthValues.AdjustmentReason)]
    [AutoTrim]
    public string Reason { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => ValidateExpense();
}

/// <summary>Asks to remove an approved expense altogether.</summary>
public class RequestExpenseVoidModel : IValidatableObject, IModel
{
    [Required]
    [MinLength(3)]
    [MaxLength(DbEntity.Expense.MaxLengthValues.AdjustmentReason)]
    [AutoTrim]
    public string Reason { get; set; } = string.Empty;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
