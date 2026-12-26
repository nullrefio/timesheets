namespace Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;

/// <summary>One kind of pay that needs a provider code: its key, what staff see, the built-in code and the kind of column it goes in.</summary>
public sealed record PayrollCodeDefinition(string Key, string Label, string DefaultCode, PayrollCodeSlotConstants Slot);

/// <summary>
/// The built-in codes. A <c>payroll_code_map</c> row replaces one; a key with no row uses the code here, so a new system exports
/// on first use. Regular and overtime hours have no code: the provider's file has columns of their own for them.
/// </summary>
public static class PayrollExportDefaults
{
    public const string DefaultBatchIdPrefix = "TS";
    public const string DefaultContractorAccount = "Contract Labor";
    public const string DefaultExpenseAccount = "Reimbursed Expenses";

    public static readonly IReadOnlyList<PayrollCodeDefinition> Codes =
    [
        new("Rate:DoubleTime", "Double time hours", "DT", PayrollCodeSlotConstants.Hours),
        new("Rate:Holiday", "Holiday hours", "HOL", PayrollCodeSlotConstants.Hours),
        new("Rate:OnCall", "On-call hours", "ONC", PayrollCodeSlotConstants.Hours),
        new("Rate:CallBack", "Call-back hours", "CALL", PayrollCodeSlotConstants.Hours),
        new("Rate:FlatShift", "Flat shift pay", "FLS", PayrollCodeSlotConstants.Earnings),
        new("Rate:FlatDay", "Flat day pay", "FLD", PayrollCodeSlotConstants.Earnings),
        new("Rate:MealsStipend", "Meals stipend", "MLS", PayrollCodeSlotConstants.Earnings),
        new("Rate:HousingStipend", "Housing stipend", "HSG", PayrollCodeSlotConstants.Earnings),
        new("Rate:PerDiem", "Per diem", "PDM", PayrollCodeSlotConstants.Earnings),
        new("Expense:Mileage", "Mileage reimbursement", "MIL", PayrollCodeSlotConstants.Earnings),
        new("Expense:Travel", "Travel reimbursement", "TRV", PayrollCodeSlotConstants.Earnings),
        new("Expense:Lodging", "Lodging reimbursement", "LDG", PayrollCodeSlotConstants.Earnings),
        new("Expense:Meals", "Meals reimbursement", "MEA", PayrollCodeSlotConstants.Earnings),
        new("Expense:Other", "Other reimbursement", "EXP", PayrollCodeSlotConstants.Earnings),
    ];

    public static PayrollCodeDefinition? Find(string key) => Codes.FirstOrDefault(x => x.Key == key);

    /// <summary>The key a payroll line is coded by, or null for a line that has none (regular and overtime time, or an unclassifiable line).</summary>
    public static string? KeyFor(DbEntity.PayrollBatchLine line, IReadOnlyDictionary<Guid, ExpenseTypeConstants> expenseTypes)
    {
        if (line.ExpenseId is { } expenseId)
        {
            var type = expenseTypes.GetValueOrDefault(expenseId, ExpenseTypeConstants.Other);
            return type is ExpenseTypeConstants.Mileage or ExpenseTypeConstants.Travel or ExpenseTypeConstants.Lodging or ExpenseTypeConstants.Meals
                ? $"Expense:{type}"
                : "Expense:Other";
        }

        return line.RateType is { } rate && Find($"Rate:{rate}") is not null ? $"Rate:{rate}" : null;
    }
}
