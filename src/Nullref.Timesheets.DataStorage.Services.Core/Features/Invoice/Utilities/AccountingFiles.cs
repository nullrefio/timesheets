using System.Globalization;
using System.Text;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;

/// <summary>A file for an accounting system to import.</summary>
public sealed record AccountingFile(string FileName, byte[] Content);

/// <summary>
/// Writes issued and paid invoices in the shapes QuickBooks imports: the QuickBooks Online invoice CSV (customer, invoice number, dates, one row per line,
/// the same invoice number repeated down its lines) and the QuickBooks Desktop IIF (an invoice and each of its payments as transactions).
/// </summary>
/// <remarks>
/// The customer is the facility's name; QuickBooks creates a customer it has not seen. Every line goes to one product, <c>Staffing Services</c>
/// (expenses to <c>Expenses</c>, corrections to <c>Adjustments</c>), which the accountant maps to income accounts once.
/// </remarks>
public static class AccountingFiles
{
    public const string ServiceItem = "Staffing Services";
    public const string ExpenseItem = "Expenses";
    public const string AdjustmentItem = "Adjustments";

    private static readonly CultureInfo s_us = CultureInfo.GetCultureInfo("en-US");

    public static readonly string[] QuickBooksOnlineColumns =
    [
        "InvoiceNo", "Customer", "InvoiceDate", "DueDate", "Terms", "Location", "Memo", "Item(Product/Service)", "ItemDescription",
        "ItemQuantity", "ItemRate", "ItemAmount", "ItemTaxCode", "ItemTaxAmount", "Service Date",
    ];

    public static AccountingFile Build(AccountingExportFormatConstants format, IReadOnlyList<DbEntity.Invoice> invoices, DateOnly from, DateOnly to)
        => format switch
        {
            AccountingExportFormatConstants.QuickBooksDesktopIif => new AccountingFile($"invoices-{from:yyyyMMdd}-{to:yyyyMMdd}.iif", Encoding.UTF8.GetBytes(Iif(invoices))),
            _ => new AccountingFile($"invoices-{from:yyyyMMdd}-{to:yyyyMMdd}-quickbooks.csv", Encoding.UTF8.GetBytes(QuickBooksOnlineCsv(invoices))),
        };

    public static string QuickBooksOnlineCsv(IReadOnlyList<DbEntity.Invoice> invoices)
    {
        var csv = new StringBuilder();
        csv.Append(string.Join(",", QuickBooksOnlineColumns)).Append("\r\n");

        foreach (var invoice in invoices)
        {
            var issued = DateOnly.FromDateTime(invoice.IssuedTimestamp!.Value);
            var terms = invoice.DueDate is { } due ? $"Net {due.DayNumber - issued.DayNumber}" : string.Empty;
            foreach (var line in invoice.InvoiceLineList.OrderBy(x => x.SortOrder))
            {
                var (quantity, rate) = QuantityAndRate(line);
                var cells = new[]
                {
                    invoice.InvoiceNumber ?? string.Empty,
                    invoice.Facility.Name,
                    Date(issued),
                    invoice.DueDate is { } d ? Date(d) : string.Empty,
                    terms,
                    string.Empty,
                    invoice.Notes ?? string.Empty,
                    ItemFor(line),
                    line.Description,
                    quantity.ToString("0.####", s_us),
                    rate.ToString("0.00##", s_us),
                    line.Amount.ToString("0.00", s_us),
                    "NON",
                    "0.00",
                    Date(invoice.PeriodEnd),
                };
                csv.Append(string.Join(",", cells.Select((x, i) => i is 0 or 1 or 4 or 5 or 6 or 7 or 8 ? CsvFormat.Text(x) : CsvFormat.Quote(x)))).Append("\r\n");
            }
        }

        return csv.ToString();
    }

    public static string Iif(IReadOnlyList<DbEntity.Invoice> invoices)
    {
        var iif = new StringBuilder();
        Row(iif, "!TRNS", "TRNSTYPE", "DATE", "ACCNT", "NAME", "AMOUNT", "DOCNUM", "MEMO");
        Row(iif, "!SPL", "TRNSTYPE", "DATE", "ACCNT", "NAME", "AMOUNT", "DOCNUM", "MEMO", "INVITEM", "QNTY", "PRICE");
        Row(iif, "!ENDTRNS");

        foreach (var invoice in invoices)
        {
            var number = invoice.InvoiceNumber ?? string.Empty;
            var customer = invoice.Facility.Name;
            var date = Date(DateOnly.FromDateTime(invoice.IssuedTimestamp!.Value));

            Row(iif, "TRNS", "INVOICE", date, "Accounts Receivable", customer, Money(invoice.Total), number, invoice.Notes ?? string.Empty);
            foreach (var line in invoice.InvoiceLineList.OrderBy(x => x.SortOrder))
            {
                var (quantity, rate) = QuantityAndRate(line);
                Row(iif, "SPL", "INVOICE", date, "Staffing Revenue", customer, Money(-line.Amount), number, line.Description, ItemFor(line),
                    Money(-quantity), rate.ToString("0.00##", s_us));
            }

            Row(iif, "ENDTRNS");

            foreach (var payment in invoice.InvoicePaymentList.OrderBy(x => x.ReceivedDate))
            {
                var paid = Date(payment.ReceivedDate);
                Row(iif, "TRNS", "PAYMENT", paid, "Undeposited Funds", customer, Money(payment.Amount), payment.Reference ?? number, $"Payment of {number}");
                Row(iif, "SPL", "PAYMENT", paid, "Accounts Receivable", customer, Money(-payment.Amount), payment.Reference ?? number, $"Payment of {number}", string.Empty, string.Empty, string.Empty);
                Row(iif, "ENDTRNS");
            }
        }

        return iif.ToString();
    }

    private static (decimal Quantity, decimal Rate) QuantityAndRate(DbEntity.InvoiceLine line)
    {
        if (line.Kind == InvoiceLineKindConstants.Expense)
            return (1m, line.Amount);
        if (line.Minutes != 0)
            return (line.Minutes / 60m, line.BillRate);
        if (line.Units != 0)
            return (line.Units, line.BillRate);
        return (1m, line.Amount);
    }

    private static string ItemFor(DbEntity.InvoiceLine line) => line.Kind switch
    {
        InvoiceLineKindConstants.Expense => ExpenseItem,
        InvoiceLineKindConstants.Adjustment => AdjustmentItem,
        _ => ServiceItem,
    };

    private static void Row(StringBuilder builder, params string[] cells)
        => builder.Append(string.Join("\t", cells.Select(Clean))).Append("\r\n");

    private static string Clean(string value) => value.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

    private static string Date(DateOnly value) => value.ToString("MM/dd/yyyy", s_us);

    private static string Money(decimal value) => value.ToString("0.00", s_us);
}
