using System.Globalization;
using System.Text.Json;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

public interface IStripeWebhookService
{
    [CommandMethod]
    Task Receive(ReceiveStripeEventModel model);
}

/// <summary>
/// Stripe's webhook: the money for an invoice arriving. Anonymous, so the <c>Stripe-Signature</c> over the exact payload is the credential; a request that is
/// not signed correctly, or arrives while no webhook secret is set, is a uniform 404.
/// </summary>
/// <remarks>
/// <para>
/// <c>checkout.session.completed</c> with a paid status records a card payment and <c>checkout.session.async_payment_succeeded</c> an ACH one (a bank debit
/// is only paid some days later). The invoice is found by the <c>invoice_id</c> metadata the payment page was made with, or by the page's id.
/// </para>
/// <para>
/// A payment is recorded once per Stripe payment id, however many times Stripe repeats the event. A full payment marks the invoice Paid; a part payment
/// is recorded and the invoice stays Issued with the rest due. Events for other things, and for an invoice that is a draft or void, are acknowledged and ignored,
/// because answering with an error makes Stripe retry for days.
/// </para>
/// </remarks>
[ScopedLifetime]
public class StripeWebhookService : ServiceBase, IStripeWebhookService
{
    private readonly StripeSettings _settings;

    public StripeWebhookService(IServiceConfiguration serviceConfiguration, StripeSettings settings)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task Receive(ReceiveStripeEventModel model)
    {
        model.Validate();
        if (!_settings.WebhookConfigured)
            throw new EntityNotFoundException("Stripe");

        if (!StripeSignature.IsValid(_settings.WebhookSecret, model.Payload, model.Signature, new DateTimeOffset(_dateService.CurrentDate, TimeSpan.Zero)))
            throw new EntityNotFoundException("Stripe");

        using var document = JsonDocument.Parse(model.Payload);
        var root = document.RootElement;
        var type = Text(root, "type");
        if (type is not ("checkout.session.completed" or "checkout.session.async_payment_succeeded"))
            return;

        if (!root.TryGetProperty("data", out var data) || !data.TryGetProperty("object", out var session))
            return;

        if (Text(session, "payment_status") != "paid")
            return;

        var paymentId = Text(session, "payment_intent") ?? Text(session, "id");
        if (paymentId is null || !session.TryGetProperty("amount_total", out var cents) || !cents.TryGetInt64(out var amountCents) || amountCents <= 0)
            return;

        var invoice = await FindInvoice(session);
        if (invoice is null)
        {
            _logger.LogWarning("Stripe payment {Payment} matched no invoice.", paymentId);
            return;
        }

        if (invoice.Status is not (InvoiceStatusConstants.Issued or InvoiceStatusConstants.Paid))
        {
            // TODO(next-phase): money that arrives for a void invoice has to be refunded by hand in the Stripe dashboard.
            _logger.LogWarning("Stripe payment {Payment} arrived for {Invoice}, which is {Status}; it was not recorded.", paymentId, invoice.InvoiceNumber, invoice.Status);
            return;
        }

        if (invoice.InvoicePaymentList.Any(x => x.ProviderPaymentId == paymentId) || await _context.InvoicePayment.AnyAsync(x => x.ProviderPaymentId == paymentId))
            return;

        var amount = amountCents / 100m;
        invoice.InvoicePaymentList.Add(new DbEntity.InvoicePayment
        {
            Amount = amount,
            ReceivedDate = DateOnly.FromDateTime(_dateService.CurrentDate),
            Method = type == "checkout.session.async_payment_succeeded" ? InvoicePaymentMethodConstants.Ach : InvoicePaymentMethodConstants.Card,
            Source = InvoicePaymentSourceConstants.Stripe,
            Reference = paymentId,
            ProviderPaymentId = paymentId,
            RecordedByName = "Stripe",
        });

        // TODO(next-phase): a payment above the amount due (a facility paying twice) is recorded in full and left for the accountant to refund or apply.
        InvoicePayments.Apply(invoice, invoice.PaidAmount + amount, _dateService.CurrentDate);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            _context.ChangeTracker.Clear();
            if (!await _context.InvoicePayment.AsNoTracking().AnyAsync(x => x.ProviderPaymentId == paymentId))
                throw;

            // A repeat of the event arrived at the same moment and won the race.
        }
    }

    private async Task<DbEntity.Invoice?> FindInvoice(JsonElement session)
    {
        if (session.TryGetProperty("metadata", out var metadata) && Guid.TryParse(Text(metadata, "invoice_id"), out var invoiceId))
        {
            var byId = await _context.Invoice.Include(x => x.InvoicePaymentList).FirstOrDefaultAsync(x => x.Id == invoiceId);
            if (byId is not null)
                return byId;
        }

        var linkId = Text(session, "payment_link");
        return linkId is null ? null : await _context.Invoice.Include(x => x.InvoicePaymentList).FirstOrDefaultAsync(x => x.PaymentLinkId == linkId);
    }

    private static string? Text(JsonElement element, string name)
        => element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
