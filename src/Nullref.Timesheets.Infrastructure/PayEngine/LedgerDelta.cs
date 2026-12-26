namespace Nullref.Timesheets.Infrastructure.PayEngine;

/// <summary>One line of a ledger: what was calculated, or what was invoiced or paid, at one rate.</summary>
/// <param name="Rate">The bill rate (invoice ledger) or pay rate (payroll ledger).</param>
public sealed record LedgerEntry(RateTypeConstants RateType, decimal Rate, int Minutes, decimal Units, decimal Amount);

/// <summary>
/// The difference between what a timesheet is now worth and what has already been invoiced (or paid)
/// for it (<c>docs/pay-rules.md</c> section 6). A negative entry is a credit, a positive one a debit.
/// </summary>
public static class LedgerDelta
{
    /// <summary>
    /// Compares line by line, keyed by (rate type, rate). Only keys whose minutes, units or amount differ are
    /// returned, each as <c>current - settled</c>. Amounts are differences of already-rounded line amounts, so
    /// nothing is re-rounded and a credit exactly cancels what it reverses.
    /// </summary>
    public static IReadOnlyList<LedgerEntry> Compute(IEnumerable<LedgerEntry> current, IEnumerable<LedgerEntry> settled)
    {
        var now = Sum(current);
        var before = Sum(settled);

        var result = new List<LedgerEntry>();
        foreach (var key in now.Keys.Union(before.Keys).OrderBy(x => x.RateType).ThenBy(x => x.Rate))
        {
            now.TryGetValue(key, out var a);
            before.TryGetValue(key, out var b);

            var minutes = (a?.Minutes ?? 0) - (b?.Minutes ?? 0);
            var units = (a?.Units ?? 0) - (b?.Units ?? 0);
            var amount = (a?.Amount ?? 0) - (b?.Amount ?? 0);

            if (minutes != 0 || units != 0 || amount != 0)
                result.Add(new LedgerEntry(key.RateType, key.Rate, minutes, units, amount));
        }

        return result;
    }

    /// <summary>
    /// The same comparison for amounts that have no rate type, such as expenses: sums each side by key and returns the keys whose totals
    /// differ, each as <c>current - settled</c>, in the order the keys first appear.
    /// </summary>
    public static IReadOnlyList<(TKey Key, decimal Amount)> ComputeAmounts<TKey>(
        IEnumerable<(TKey Key, decimal Amount)> current, IEnumerable<(TKey Key, decimal Amount)> settled)
        where TKey : notnull
    {
        var now = current.GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var before = settled.GroupBy(x => x.Key).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

        var result = new List<(TKey, decimal)>();
        foreach (var key in now.Keys.Concat(before.Keys.Where(k => !now.ContainsKey(k))))
        {
            var amount = now.GetValueOrDefault(key) - before.GetValueOrDefault(key);
            if (amount != 0)
                result.Add((key, amount));
        }

        return result;
    }

    private static Dictionary<(RateTypeConstants RateType, decimal Rate), LedgerEntry> Sum(IEnumerable<LedgerEntry> entries)
        => entries
            .GroupBy(x => (x.RateType, x.Rate))
            .ToDictionary(
                g => g.Key,
                g => new LedgerEntry(g.Key.RateType, g.Key.Rate, g.Sum(x => x.Minutes), g.Sum(x => x.Units), g.Sum(x => x.Amount)));
}
