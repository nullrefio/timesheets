using Nullref.Timesheets.Infrastructure.PayEngine;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Utilities;

/// <summary>One credit (negative) or debit (positive) for an expense that changed after it was settled.</summary>
/// <param name="ExpenseId">The expense that now counts for it, or the original when it was voided.</param>
public sealed record ExpenseAdjustment(Guid TimesheetId, Guid ExpenseId, string Description, decimal Amount);

/// <summary>
/// What corrected expenses owe on the next invoice or payroll batch (PLAN.md D7, Step 32). The lines already issued for an expense are the
/// ledger; the adjustment is what the expense is worth now minus that ledger, so a correction is settled exactly once however many
/// invoices or batches follow it. Pure; nothing is saved.
/// </summary>
public static class ExpenseLedger
{
    /// <param name="expenses">Every expense row (corrections too) of the timesheets being checked.</param>
    /// <param name="amountOf">What an effective row is worth in this ledger: its bill amount (zero when not billable) or its pay amount.</param>
    /// <param name="ledger">The expense and adjustment lines already issued, by the expense row they name.</param>
    public static List<ExpenseAdjustment> Compute(
        IReadOnlyCollection<DbEntity.Expense> expenses,
        Func<DbEntity.Expense, decimal> amountOf,
        IEnumerable<(Guid ExpenseId, decimal Amount)> ledger)
    {
        var roots = DerivedTotals.ExpenseRoots(expenses);
        var byId = expenses.ToDictionary(x => x.Id);
        var effective = DerivedTotals.EffectiveExpenses(expenses).OrderBy(x => x.ExpenseDate).ThenBy(x => x.Description).ToList();

        var current = effective.Select(x => (Root: roots[x.Id], Amount: amountOf(x)));
        var settled = ledger.Where(x => roots.ContainsKey(x.ExpenseId)).Select(x => (Root: roots[x.ExpenseId], x.Amount));

        var result = new List<ExpenseAdjustment>();
        foreach (var (root, amount) in LedgerDelta.ComputeAmounts(current, settled))
        {
            var row = effective.FirstOrDefault(x => roots[x.Id] == root) ?? byId[root];
            result.Add(new ExpenseAdjustment(row.TimesheetId, row.Id, $"{row.ExpenseType}: {row.Description}", amount));
        }

        return result;
    }
}
