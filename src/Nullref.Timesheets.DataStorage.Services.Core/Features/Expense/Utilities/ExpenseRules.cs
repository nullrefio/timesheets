using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;

/// <summary>What an expense is worth to the clinician (pay) and to the facility (bill).</summary>
public sealed record ExpensePrice(decimal PayAmount, decimal BillAmount, decimal? PayRatePerMile, decimal? BillRatePerMile);

/// <summary>
/// The pricing and policy rules for an expense, shared by saving an expense, correcting one and submitting a timesheet so the three cannot
/// drift apart (PLAN.md Step 32). Nothing here saves.
/// </summary>
public static class ExpenseRules
{
    /// <summary>
    /// Mileage is miles times the rate in force on the expense date, for pay and for billing separately. Anything else is the amount the
    /// clinician entered for pay, and for billing that plus the facility's markup.
    /// </summary>
    public static async Task<ExpensePrice> Price(
        DataContext context, DbEntity.Assignment assignment, DbEntity.Facility facility,
        ExpenseTypeConstants type, DateOnly date, decimal? miles, decimal? amount)
    {
        if (type == ExpenseTypeConstants.Mileage)
        {
            var (pay, bill) = await MileageRates.Resolve(context, assignment.Id, facility.Id, date);
            return new ExpensePrice(MileageRates.Amount(miles!.Value, pay), MileageRates.Amount(miles.Value, bill), pay, bill);
        }

        var payAmount = amount!.Value;
        var billAmount = MoneyRounding.Round(payAmount * (1m + facility.ExpenseMarkupPercent / 100m));
        return new ExpensePrice(payAmount, billAmount, null, null);
    }

    /// <summary>
    /// Applies the facility's caps for the expense's type. <paramref name="replacing"/> names rows that the expense being saved stands in
    /// for (itself, or the expense a correction replaces), so they are not counted twice toward the day's limit.
    /// </summary>
    public static async Task ThrowIfOverPolicy(
        DataContext context, DbEntity.Facility facility, Guid timesheetId, ExpenseTypeConstants type, DateOnly date,
        decimal payAmount, IReadOnlyCollection<Guid> replacing)
    {
        var policy = await context.ExpensePolicy.AsNoTracking()
            .FirstOrDefaultAsync(x => x.FacilityId == facility.Id && x.ExpenseType == type);
        if (policy is null)
            return;

        var label = TypeLabel(type);

        if (policy.MaxPerItem is { } perItem && payAmount > perItem)
            throw new RequestValidationException("Amount", $"{label} is limited to {Money(perItem)} per item at {facility.Name}; this one is {Money(payAmount)}.");

        if (policy.MaxPerDay is { } perDay)
        {
            var sameDay = DerivedTotals.EffectiveExpenses(await context.Expense.AsNoTracking().Where(x => x.TimesheetId == timesheetId).ToListAsync())
                .Where(x => x.ExpenseType == type && x.ExpenseDate == date && !replacing.Contains(x.Id))
                .Sum(x => x.PayAmount);

            if (sameDay + payAmount > perDay)
                throw new RequestValidationException("Amount",
                    $"{label} is limited to {Money(perDay)} per day at {facility.Name}; {Money(sameDay)} is already claimed on {date:yyyy-MM-dd} and this adds {Money(payAmount)}.");
        }
    }

    /// <summary>The amount above which an expense of this type needs a receipt at the facility; null for mileage, which has none.</summary>
    public static decimal? ReceiptThreshold(ExpenseTypeConstants type, IEnumerable<DbEntity.ExpensePolicy> policies)
    {
        if (type == ExpenseTypeConstants.Mileage)
            return null;

        return policies.FirstOrDefault(x => x.ExpenseType == type)?.ReceiptRequiredOver ?? DbEntity.ExpensePolicy.DefaultReceiptRequiredOver;
    }

    /// <summary>The expenses that count, are over their receipt threshold, and have no receipt.</summary>
    public static async Task<List<(DbEntity.Expense Expense, decimal Threshold)>> MissingReceipts(DataContext context, Guid timesheetId, Guid facilityId)
    {
        var policies = await context.ExpensePolicy.AsNoTracking().Where(x => x.FacilityId == facilityId).ToListAsync();
        var expenses = DerivedTotals.EffectiveExpenses(await context.Expense.AsNoTracking().Where(x => x.TimesheetId == timesheetId).ToListAsync()).ToList();

        var ids = expenses.Select(x => x.Id).ToList();
        var withReceipt = (await context.ExpenseReceipt.AsNoTracking().Where(x => ids.Contains(x.ExpenseId)).Select(x => x.ExpenseId).ToListAsync()).ToHashSet();

        var result = new List<(DbEntity.Expense, decimal)>();
        foreach (var expense in expenses.OrderBy(x => x.ExpenseDate))
        {
            var threshold = ReceiptThreshold(expense.ExpenseType, policies);
            if (threshold is { } limit && expense.PayAmount > limit && !withReceipt.Contains(expense.Id))
                result.Add((expense, limit));
        }

        return result;
    }

    public static string TypeLabel(ExpenseTypeConstants type) => type switch
    {
        ExpenseTypeConstants.Mileage => "Mileage",
        ExpenseTypeConstants.Travel => "Travel",
        ExpenseTypeConstants.Lodging => "Lodging",
        ExpenseTypeConstants.Meals => "Meals",
        _ => "Other expenses",
    };

    public static string Money(decimal value) => value.ToString("C2", System.Globalization.CultureInfo.GetCultureInfo("en-US"));
}
