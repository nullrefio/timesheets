using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

/// <summary>Emails an invoice to everyone who gets a facility's invoices. Internal: not an API operation, no permission check (the callers have made theirs).</summary>
public interface IInvoiceMailer
{
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="kind">Either <see cref="NotificationKindConstants.InvoiceIssued"/> or <see cref="NotificationKindConstants.InvoiceReminder"/>.</param>
    /// <param name="timing">For a reminder: what to say about the due date ("is due in 3 days").</param>
    /// <returns>How many emails were queued.</returns>
    Task<int> Send(Guid invoiceId, NotificationKindConstants kind, string timing = "");
}

/// <summary>
/// The facility's main billing contact is written to, with its cc contacts copied; every other contact gets an email of their own. A facility with no main
/// contact writes to its first extra contact. The invoice PDF (and for a first send, the timesheet backup) is attached when the email goes out.
/// </summary>
[ScopedLifetime]
public class InvoiceMailer : ServiceBase, IInvoiceMailer
{
    private readonly INotificationService _notifications;
    private readonly InvoiceSettings _agency;

    public InvoiceMailer(IServiceConfiguration serviceConfiguration, INotificationService notifications, InvoiceSettings agency)
        : base(serviceConfiguration)
    {
        _notifications = notifications.ThrowIfArgumentNull();
        _agency = agency.ThrowIfArgumentNull();
    }

    public async Task<int> Send(Guid invoiceId, NotificationKindConstants kind, string timing = "")
    {
        var invoice = await _context.Invoice.AsNoTracking()
            .Include(x => x.Facility)
            .FirstOrDefaultAsync(x => x.Id == invoiceId);
        if (invoice is null)
            return 0;

        var facility = invoice.Facility;
        var contacts = await _context.FacilityBillingContact.AsNoTracking()
            .Where(x => x.FacilityId == facility.Id)
            .OrderBy(x => x.Name)
            .ToListAsync();

        var recipients = new List<(string Email, string Name, bool IsCc)>();
        if (!string.IsNullOrWhiteSpace(facility.BillingContactEmail))
            recipients.Add((facility.BillingContactEmail, facility.BillingContactName ?? facility.Name, false));
        foreach (var contact in contacts)
            if (!recipients.Any(x => string.Equals(x.Email, contact.Email, StringComparison.OrdinalIgnoreCase)))
                recipients.Add((contact.Email, contact.Name, contact.IsCc));

        if (recipients.Count == 0)
            return 0;

        // The main contact is written to; without one the first extra contact is, whether or not it was marked cc.
        var primary = recipients[0];
        var cc = recipients.Skip(1).Where(x => x.IsCc).Select(x => x.Email).ToList();
        var own = recipients.Skip(1).Where(x => !x.IsCc).ToList();

        var data = new NotificationData()
            .With("invoiceNumber", invoice.InvoiceNumber)
            .With("agency", _agency.AgencyName)
            .With("facility", facility.Name)
            .With("total", NotificationFormat.Money(invoice.Total))
            .With("amountDue", NotificationFormat.Money(invoice.Total - invoice.PaidAmount))
            .With("dueDate", invoice.DueDate is { } due ? NotificationFormat.Date(due) : string.Empty)
            .With("timing", timing)
            .With("url", invoice.PaymentUrl);

        async Task Queue((string Email, string Name, bool IsCc) to, IReadOnlyList<string> copied)
            => await _notifications.Send(new NotificationRequest
            {
                Kind = kind,
                Email = to.Email,
                Name = to.Name,
                Cc = copied,
                RelatedEntityType = "Invoice",
                RelatedEntityId = invoice.Id,
                Data = data,
            });

        await Queue(primary, cc);
        foreach (var contact in own)
            await Queue(contact, []);

        return 1 + own.Count;
    }
}
