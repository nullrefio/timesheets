namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

/// <summary>What one run of the accounting sync did.</summary>
public sealed record AccountingSyncResult(int Customers, int Invoices, int Payments, int Failures);

/// <summary>Pushes issued invoices and their payments to the connected accounting system. Internal: run by a recurring job, not an API operation.</summary>
public interface IAccountingSyncRunner
{
    /// <summary>True when an accounting system is connected.</summary>
    bool IsEnabled { get; }

    Task<AccountingSyncResult> Run();
}

/// <summary>
/// Creates the facility as a customer once, each issued invoice once, and each payment once, remembering the accounting system's ids on the rows so a
/// repeat run does nothing. An invoice that fails is logged and tried again on the next run; one failure never stops the others.
/// </summary>
[ScopedLifetime]
public class AccountingSyncRunner : ServiceBase, IAccountingSyncRunner
{
    private const int BatchSize = 50;

    private readonly IAccountingSync? _sync;

    public AccountingSyncRunner(IServiceConfiguration serviceConfiguration, IEnumerable<IAccountingSync> syncs)
        : base(serviceConfiguration)
    {
        _sync = syncs.ThrowIfArgumentNull().FirstOrDefault();
    }

    public bool IsEnabled => _sync is not null;

    public async Task<AccountingSyncResult> Run()
    {
        if (_sync is null)
            return new AccountingSyncResult(0, 0, 0, 0);

        int customers = 0, invoices = 0, payments = 0, failures = 0;

        var pending = await _context.Invoice
            .Include(x => x.Facility)
            .Include(x => x.InvoiceLineList)
            .Include(x => x.InvoicePaymentList)
            .Where(x => (x.Status == InvoiceStatusConstants.Issued || x.Status == InvoiceStatusConstants.Paid)
                && (x.AccountingExternalId == null || x.InvoicePaymentList.Any(p => p.AccountingExternalId == null)))
            .OrderBy(x => x.IssuedTimestamp)
            .Take(BatchSize)
            .ToListAsync();

        foreach (var invoice in pending)
        {
            try
            {
                var facility = invoice.Facility;
                if (facility.AccountingCustomerId is null)
                {
                    facility.AccountingCustomerId = await _sync.EnsureCustomer(new AccountingCustomer(facility.Name, facility.BillingContactEmail, null));
                    await _context.SaveChangesAsync();
                    customers++;
                }

                if (invoice.AccountingExternalId is null)
                {
                    var lines = invoice.InvoiceLineList.OrderBy(x => x.SortOrder).Select(x =>
                    {
                        var quantity = x.Kind == InvoiceLineKindConstants.Expense ? 1m : x.Minutes != 0 ? x.Minutes / 60m : x.Units != 0 ? x.Units : 1m;
                        var rate = x.Kind == InvoiceLineKindConstants.Expense || quantity == 1m && x.Minutes == 0 && x.Units == 0 ? x.Amount : x.BillRate;
                        return new AccountingInvoiceLine(x.Description, quantity, rate, x.Amount);
                    }).ToList();

                    invoice.AccountingExternalId = await _sync.CreateInvoice(new AccountingInvoice(
                        invoice.InvoiceNumber!, facility.AccountingCustomerId, DateOnly.FromDateTime(invoice.IssuedTimestamp!.Value), invoice.DueDate, invoice.Notes, lines));
                    await _context.SaveChangesAsync();
                    invoices++;
                }

                foreach (var payment in invoice.InvoicePaymentList.Where(x => x.AccountingExternalId is null).OrderBy(x => x.ReceivedDate))
                {
                    payment.AccountingExternalId = await _sync.CreatePayment(new AccountingPayment(
                        invoice.AccountingExternalId, facility.AccountingCustomerId, payment.Amount, payment.ReceivedDate, payment.Reference));
                    await _context.SaveChangesAsync();
                    payments++;
                }
            }
            catch (Exception exception)
            {
                failures++;
                _logger.LogWarning(exception, "Invoice {Invoice} could not be synced to {Provider}; it is tried again on the next run.", invoice.InvoiceNumber, _sync.Provider);
            }
        }

        return new AccountingSyncResult(customers, invoices, payments, failures);
    }
}
