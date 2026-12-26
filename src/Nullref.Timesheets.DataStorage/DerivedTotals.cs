using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.DataStorage;

/// <summary>
/// Totals stored on a parent row so a list can sort, filter and sum on them without loading the children:
/// <c>timesheet.paid_minutes</c>, <c>timesheet.bill_total</c> and <c>invoice.total</c>.
/// </summary>
/// <remarks>
/// <see cref="DataContext.SaveChangesAsync(bool, CancellationToken)"/> calls <see cref="ApplyAsync"/> before it saves, so a total changes in the
/// same save as the rows it summarises. The rows are read through the change tracker (added and changed ones as they will be saved, deleted
/// ones left out) plus whatever else the database holds for the parent. A test compares every stored total with a fresh calculation.
/// </remarks>
public static class DerivedTotals
{
    /// <summary>
    /// The entries that count toward pay and billing: not void, not a pending or rejected correction, and not replaced by an approved
    /// correction (<c>docs/pay-rules.md</c> section 6).
    /// </summary>
    public static IEnumerable<ShiftEntry> Effective(IEnumerable<ShiftEntry> entries)
    {
        var list = entries.ToList();
        var replaced = list
            .Where(a => a.AdjustsEntryId is not null && a.CorrectionStatus == CorrectionStatusConstants.Approved)
            .Select(a => a.AdjustsEntryId!.Value)
            .ToHashSet();

        return list.Where(x => !x.IsVoid
            && (x.CorrectionStatus == CorrectionStatusConstants.NotApplicable || x.CorrectionStatus == CorrectionStatusConstants.Approved)
            && !replaced.Contains(x.Id));
    }

    /// <summary>
    /// The expenses that count toward pay and billing: the expense counterpart of <see cref="Effective(IEnumerable{ShiftEntry})"/>. Not void,
    /// not a pending or rejected correction, and not replaced by an approved correction.
    /// </summary>
    public static IEnumerable<Expense> EffectiveExpenses(IEnumerable<Expense> expenses)
    {
        var list = expenses.ToList();
        var replaced = list
            .Where(a => a.AdjustsExpenseId is not null && a.CorrectionStatus == CorrectionStatusConstants.Approved)
            .Select(a => a.AdjustsExpenseId!.Value)
            .ToHashSet();

        return list.Where(x => !x.IsVoid
            && (x.CorrectionStatus == CorrectionStatusConstants.NotApplicable || x.CorrectionStatus == CorrectionStatusConstants.Approved)
            && !replaced.Contains(x.Id));
    }

    /// <summary>
    /// The original expense each row descends from, keyed by row id. A correction of a correction still resolves to the first expense, so
    /// everything ever said about one expense is settled on one key.
    /// </summary>
    public static Dictionary<Guid, Guid> ExpenseRoots(IEnumerable<Expense> expenses)
    {
        var byId = expenses.ToDictionary(x => x.Id);
        var roots = new Dictionary<Guid, Guid>();
        foreach (var expense in byId.Values)
        {
            var current = expense;
            var guard = 0;
            while (current.AdjustsExpenseId is { } parent && byId.TryGetValue(parent, out var next) && guard++ < 100)
                current = next;
            roots[expense.Id] = current.Id;
        }

        return roots;
    }

    public static int PaidMinutes(IEnumerable<ShiftEntry> entries)
        => Effective(entries).Sum(x => FacilityCalendar.PaidMinutes(x.StartTimestamp, x.EndTimestamp, x.UnpaidBreakMinutes));

    public static async Task ApplyAsync(DataContext context, CancellationToken cancellationToken)
    {
        var changed = context.ChangeTracker.Entries()
            .Where(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();
        if (changed.Count == 0) return;

        var timesheetIds = changed.Select(x => x.Entity)
            .Select(x => x switch
            {
                ShiftEntry entry => (Guid?)entry.TimesheetId,
                CalculatedLine line => line.TimesheetId,
                _ => null,
            })
            .Where(x => x is not null).Select(x => x!.Value)
            .ToHashSet();

        var invoiceIds = changed.Select(x => x.Entity)
            .Select(x => x switch
            {
                InvoiceLine line => (Guid?)line.InvoiceId,
                Invoice invoice when invoice.InvoiceLineList.Count > 0 => invoice.Id,
                _ => null,
            })
            .Where(x => x is not null).Select(x => x!.Value)
            .ToHashSet();

        foreach (var id in timesheetIds)
            await ApplyTimesheetAsync(context, id, cancellationToken);
        foreach (var id in invoiceIds)
            await ApplyInvoiceAsync(context, id, cancellationToken);
    }

    private static async Task ApplyTimesheetAsync(DataContext context, Guid id, CancellationToken cancellationToken)
    {
        var timesheet = await context.Timesheet.FindAsync([id], cancellationToken);
        if (timesheet is null) return;

        var entries = await Current(context, context.ShiftEntry, x => x.TimesheetId == id, x => x.Id, cancellationToken);
        var lines = await Current(context, context.CalculatedLine, x => x.TimesheetId == id, x => x.Id, cancellationToken);

        timesheet.PaidMinutes = PaidMinutes(entries);
        timesheet.BillTotal = lines.Count == 0 ? null : lines.Sum(x => x.BillAmount);
    }

    private static async Task ApplyInvoiceAsync(DataContext context, Guid id, CancellationToken cancellationToken)
    {
        var invoice = await context.Invoice.FindAsync([id], cancellationToken);
        if (invoice is null) return;

        var lines = await Current(context, context.InvoiceLine, x => x.InvoiceId == id, x => x.Id, cancellationToken);
        invoice.Total = lines.Sum(x => x.Amount);
    }

    /// <summary>The rows matching <paramref name="match"/> as they will be after this save: saved ones, plus added ones, minus deleted ones.</summary>
    private static async Task<List<T>> Current<T>(
        DataContext context, DbSet<T> set, System.Linq.Expressions.Expression<Func<T, bool>> match, Func<T, Guid> key, CancellationToken cancellationToken)
        where T : class
    {
        var predicate = match.Compile();
        var rows = new Dictionary<Guid, T>();

        // Added rows have no database row yet; the query returns the rest, tracked ones with their current values.
        foreach (var entry in context.ChangeTracker.Entries<T>().Where(x => x.State == EntityState.Added && predicate(x.Entity)))
            rows[key(entry.Entity)] = entry.Entity;
        foreach (var row in await set.Where(match).ToListAsync(cancellationToken))
            rows[key(row)] = row;

        return rows.Values.Where(x => context.Entry(x).State != EntityState.Deleted).ToList();
    }
}
