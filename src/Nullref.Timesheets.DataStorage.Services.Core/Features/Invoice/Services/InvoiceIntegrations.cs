using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

/// <summary>What the payment provider needs to make a page where a facility can pay an invoice.</summary>
public sealed record PaymentLinkRequest(Guid InvoiceId, string InvoiceNumber, string FacilityName, decimal AmountDue, string? CustomerEmail);

/// <summary>A payment page: the provider's id for it, and the address to send the facility to.</summary>
public sealed record PaymentLink(string Id, string Url);

/// <summary>
/// Makes the card and ACH payment page of an issued invoice. Implemented by an integration project that registers only when it is configured;
/// with none registered, an invoice is issued without a page and is paid by check, ACH or wire and recorded by hand.
/// </summary>
public interface IPaymentLinkProvider
{
    Task<PaymentLink?> Create(PaymentLinkRequest request, CancellationToken cancellationToken = default);
}

public sealed record AccountingCustomer(string Name, string? Email, string? ExistingId);

public sealed record AccountingInvoiceLine(string Description, decimal Quantity, decimal UnitPrice, decimal Amount);

public sealed record AccountingInvoice(string Number, string CustomerId, DateOnly Date, DateOnly? DueDate, string? Memo, IReadOnlyList<AccountingInvoiceLine> Lines);

public sealed record AccountingPayment(string InvoiceExternalId, string CustomerId, decimal Amount, DateOnly Date, string? Reference);

/// <summary>
/// A connected accounting system (QuickBooks Online). Implemented by an integration project that registers only when its credentials exist.
/// Each method returns the system's id for what it created; a failure throws and the sync tries again on its next run.
/// </summary>
public interface IAccountingSync
{
    string Provider { get; }

    Task<string> EnsureCustomer(AccountingCustomer customer, CancellationToken cancellationToken = default);

    Task<string> CreateInvoice(AccountingInvoice invoice, CancellationToken cancellationToken = default);

    Task<string> CreatePayment(AccountingPayment payment, CancellationToken cancellationToken = default);
}

public sealed record AccountingConnectionState(string RealmId, string RefreshToken);

/// <summary>Keeps the rotating refresh token of an accounting connection. Internal: not an API operation.</summary>
public interface IAccountingConnectionStore
{
    Task<AccountingConnectionState?> Get(string provider);

    Task Save(string provider, string realmId, string refreshToken);
}

[ScopedLifetime]
public class AccountingConnectionStore : ServiceBase, IAccountingConnectionStore
{
    public AccountingConnectionStore(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<AccountingConnectionState?> Get(string provider)
    {
        var row = await _context.AccountingConnection.AsNoTracking().FirstOrDefaultAsync(x => x.Provider == provider);
        return row is null ? null : new AccountingConnectionState(row.RealmId, row.RefreshToken);
    }

    public async Task Save(string provider, string realmId, string refreshToken)
    {
        var row = await _context.AccountingConnection.FirstOrDefaultAsync(x => x.Provider == provider);
        if (row is null)
        {
            row = new DbEntity.AccountingConnection { Provider = provider };
            _context.AccountingConnection.Add(row);
        }

        row.RealmId = realmId;
        row.RefreshToken = refreshToken;
        await _context.SaveChangesAsync();
    }
}

/// <summary>The invoice PDF with no caller, for the email that carries it. Internal: not an API operation, no permission check.</summary>
public interface IInvoiceAttachments
{
    /// <returns>The PDF, or null when the invoice does not exist.</returns>
    Task<InvoicePdfModel?> ForInvoice(Guid invoiceId);
}

[ScopedLifetime]
public class InvoiceAttachments : ServiceBase, IInvoiceAttachments
{
    private readonly IInvoicePdfRenderer _renderer;

    public InvoiceAttachments(IServiceConfiguration serviceConfiguration, IInvoicePdfRenderer renderer)
        : base(serviceConfiguration)
    {
        _renderer = renderer.ThrowIfArgumentNull();
    }

    public async Task<InvoicePdfModel?> ForInvoice(Guid invoiceId)
    {
        var invoice = await _context.Invoice.AsNoTracking()
            .Include(x => x.Facility)
            .Include(x => x.InvoiceLineList)
            .Include(x => x.InvoicePaymentList)
            .FirstOrDefaultAsync(x => x.Id == invoiceId);
        if (invoice is null)
            return null;

        var model = invoice.ToDetailModel();
        var name = model.InvoiceNumber ?? $"draft-{model.InvoiceId:N}";
        return new InvoicePdfModel { FileName = $"{name}.pdf", Content = _renderer.Render(model, invoice.Facility.ToModel()) };
    }
}
