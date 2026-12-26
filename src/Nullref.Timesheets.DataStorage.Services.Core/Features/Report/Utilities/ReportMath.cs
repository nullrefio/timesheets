namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Report.Utilities;

/// <summary>An invoice as the receivables arithmetic sees it: when it was issued, voided and paid, and what was received against it.</summary>
public sealed record ReceivableInvoice(
    Guid FacilityId,
    DateOnly Issued,
    DateOnly? Voided,
    DateOnly? DueDate,
    decimal Total,
    IReadOnlyList<(DateOnly Date, decimal Amount)> Payments);

/// <summary>The small pieces of arithmetic behind the overview cards, kept free of the database so each can be checked by hand.</summary>
public static class ReportMath
{
    /// <summary>The length of the sales window DSO is measured over.</summary>
    public const int DsoDays = 90;

    /// <summary>The value at fraction <paramref name="p"/> (0 to 1) of an ascending list, interpolating between neighbours. Null for an empty list.</summary>
    public static decimal? Percentile(IReadOnlyList<decimal> ascending, decimal p)
    {
        if (ascending.Count == 0)
            return null;

        var position = (ascending.Count - 1) * p;
        var low = (int)Math.Floor(position);
        var high = (int)Math.Ceiling(position);
        return ascending[low] + (ascending[high] - ascending[low]) * (position - low);
    }

    /// <summary>The middle value of an unsorted list, or null when it is empty.</summary>
    public static decimal? Median(IEnumerable<decimal> values) => Percentile(values.Order().ToList(), 0.5m);

    public static decimal? Rounded(decimal? value) => value is null ? null : Math.Round(value.Value, 1, MidpointRounding.AwayFromZero);

    /// <summary>What was still owed on <paramref name="invoice"/> at the end of <paramref name="day"/>: nothing before it was issued or after it was voided.</summary>
    public static decimal OutstandingAt(ReceivableInvoice invoice, DateOnly day)
    {
        if (invoice.Issued > day || (invoice.Voided is { } voided && voided <= day))
            return 0m;

        var received = invoice.Payments.Where(x => x.Date <= day).Sum(x => x.Amount);
        return Math.Max(0m, invoice.Total - received);
    }

    /// <summary>
    /// Days sales outstanding at <paramref name="day"/>: what customers owed that evening divided by what was invoiced over the 90 days up to and including it,
    /// times 90. Null when nothing was invoiced in the window, because the ratio means nothing then.
    /// </summary>
    public static decimal? Dso(IEnumerable<ReceivableInvoice> invoices, DateOnly day, Guid? facilityId = null)
    {
        var list = invoices.Where(x => facilityId is null || x.FacilityId == facilityId).ToList();
        var from = day.AddDays(-(DsoDays - 1));
        var billed = list.Where(x => x.Voided is null && x.Issued >= from && x.Issued <= day).Sum(x => x.Total);
        if (billed <= 0m)
            return null;

        var outstanding = list.Sum(x => OutstandingAt(x, day));
        return Rounded(outstanding / billed * DsoDays);
    }

    /// <summary>Whole days a facility usually pays after the due date, from invoices that were paid in full. Never negative; 0 with no history.</summary>
    public static int UsualDaysLate(IEnumerable<ReceivableInvoice> invoices, Guid facilityId)
    {
        var late = invoices
            .Where(x => x.FacilityId == facilityId && x.DueDate is not null && x.Voided is null && x.Payments.Count > 0)
            .Select(x => (Due: x.DueDate!.Value, Paid: x.Payments.Sum(p => p.Amount) >= x.Total ? x.Payments.Max(p => p.Date) : (DateOnly?)null))
            .Where(x => x.Paid is not null)
            .Select(x => Math.Max(0, x.Paid!.Value.DayNumber - x.Due.DayNumber))
            .ToList();
        return late.Count == 0 ? 0 : (int)Math.Round(late.Average(), MidpointRounding.AwayFromZero);
    }

    /// <summary>
    /// Which 30-day future bucket (0: days 1 to 30, 1: 31 to 60, 2: 61 to 90) cash expected on <paramref name="expected"/> lands in. Anything already due
    /// counts in the first; anything beyond 90 days is left out (null).
    /// </summary>
    public static int? FutureBucket(DateOnly expected, DateOnly today)
    {
        var days = Math.Max(1, expected.DayNumber - today.DayNumber);
        return days > 3 * 30 ? null : (days - 1) / 30;
    }

    /// <summary>The 30-day past bucket (0 oldest, 2 newest, which ends today) a payment received on <paramref name="received"/> falls in, or null outside the last 90 days.</summary>
    public static int? PastBucket(DateOnly received, DateOnly today)
    {
        var ago = today.DayNumber - received.DayNumber;
        return ago is < 0 or >= 3 * 30 ? null : 2 - ago / 30;
    }
}
