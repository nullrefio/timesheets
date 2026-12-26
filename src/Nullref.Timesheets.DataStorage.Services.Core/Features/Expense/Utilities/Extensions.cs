using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;

public static class Extensions
{
    /// <summary>Maps the expense; <c>Receipts</c> is left empty for the caller to fill (see <c>ExpenseService.GetModels</c>).</summary>
    public static ExpenseModel ToModel(this DbEntity.Expense item) => new()
    {
        ExpenseId = item.Id,
        TimesheetId = item.TimesheetId,
        ExpenseType = item.ExpenseType,
        ExpenseDate = LocalDate.FromDateOnly(item.ExpenseDate),
        Description = item.Description,
        Amount = item.PayAmount,
        BillAmount = item.BillAmount,
        Miles = item.Miles,
        RatePerMile = item.PayRatePerMile,
        BillRatePerMile = item.BillRatePerMile,
        FromText = item.FromText,
        ToText = item.ToText,
        IsBillable = item.IsBillable,
        AdjustsExpenseId = item.AdjustsExpenseId,
        IsVoid = item.IsVoid,
        CorrectionStatus = item.CorrectionStatus,
        AdjustmentReason = item.AdjustmentReason,
    };
}
