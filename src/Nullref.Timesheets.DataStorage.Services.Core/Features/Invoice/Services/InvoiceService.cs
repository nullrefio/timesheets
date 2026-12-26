using NodaTime;
using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;

public interface IInvoiceService
{
    [QueryMethod]
    Task<PaginatedResponseModel<InvoiceListModel>> List(InvoiceQueryModel query);
    [QueryMethod("Find")]
    Task<InvoiceModel> Get(Guid invoiceId);
    [CommandMethod]
    Task<InvoiceModel> CreateDraft(CreateInvoiceDraftModel model);
    [CommandMethod]
    Task<InvoiceModel> Rebuild(Guid invoiceId);
    [CommandMethod]
    Task DeleteDraft(Guid invoiceId);
    [CommandMethod]
    Task<InvoiceModel> Issue(Guid invoiceId, IssueInvoiceModel model);
    [CommandMethod]
    Task<InvoiceModel> Send(Guid invoiceId);
    [CommandMethod]
    Task<InvoiceModel> Void(Guid invoiceId, VoidInvoiceModel model);
    [CommandMethod]
    Task<InvoiceModel> RecordPayment(Guid invoiceId, SaveInvoicePaymentModel model);
    [CommandMethod]
    Task<InvoiceModel> DeletePayment(Guid invoiceId, Guid paymentId);
    [QueryMethod]
    Task<AccountingExportModel> GetAccountingExport(AccountingExportQueryModel query);
    [QueryMethod]
    Task<InvoicePdfModel> GetPdf(Guid invoiceId);
    [QueryMethod]
    Task<InvoiceLineSourceModel> GetLineSource(Guid invoiceId, Guid invoiceLineId);
}

/// <summary>
/// Invoices for a facility and period, built from approved timesheets and billable expenses.
/// </summary>
/// <remarks>
/// <para>Lifecycle: <c>Draft</c> → <c>Issued</c> → <c>Paid</c>, or <c>Issued</c> → <c>Void</c>.</para>
/// <list type="bullet">
/// <item><b>Draft</b>: lines are a snapshot from <see cref="InvoiceBuilder"/>. Nothing is locked and there is no number.
/// <see cref="Rebuild"/> refreshes it; <see cref="DeleteDraft"/> discards it.</item>
/// <item><b>Issue</b>: refuses if the draft no longer matches what would be built now (the user reviewed one
/// thing and must not be issued another), takes the next gap-free number in a transaction, and locks the
/// timesheets as <c>Invoiced</c>.</item>
/// <item><b>Pay</b>: issuing also makes a card and ACH payment page when a payment provider is configured, and emails the billing contacts the
/// invoice, its PDF and the timesheet backups. Payments are recorded against the invoice (by hand, or by the provider's webhook); once they cover the
/// total the invoice is <c>Paid</c>. A part payment leaves it <c>Issued</c> with the amount due shown.</item>
/// <item><b>Void</b>: keeps the number, records why, and unlocks the timesheets so they can be invoiced again. It is
/// refused while a later issued invoice carries correction lines for the same timesheets (void that one first), and for an invoice with payments.</item>
/// </list>
/// Reads need <c>InvoiceView</c> (an approver sees only issued-or-later invoices of their own facilities); every
/// change needs <c>InvoiceManage</c>.
/// </remarks>
[ScopedLifetime]
public class InvoiceService : ServiceBase, IInvoiceService
{
    private readonly IInvoiceNumberGenerator _numbers;
    private readonly IInvoicePdfRenderer _renderer;
    private readonly IInvoiceMailer _mailer;
    private readonly IPaymentLinkProvider? _paymentLinks;

    public InvoiceService(
        IServiceConfiguration serviceConfiguration, IInvoiceNumberGenerator numbers,
        IInvoicePdfRenderer renderer, IInvoiceMailer mailer, IEnumerable<IPaymentLinkProvider> paymentLinks)
        : base(serviceConfiguration)
    {
        _numbers = numbers.ThrowIfArgumentNull();
        _renderer = renderer.ThrowIfArgumentNull();
        _mailer = mailer.ThrowIfArgumentNull();
        _paymentLinks = paymentLinks.ThrowIfArgumentNull().FirstOrDefault();
    }

    public async Task<PaginatedResponseModel<InvoiceListModel>> List(InvoiceQueryModel query)
    {
        query.Validate();

        return await (await Visible())
            .WhereNotNull(query.FacilityId, v => x => x.FacilityId == v)
            .WhereNotNull(query.Status, v => x => x.Status == v)
            .WhereContainsCi(_context.Database.IsRelational(), query.Search, x => x.InvoiceNumber, x => x.Facility.Name)
            .Include(x => x.Facility)
            .Mapper(query, x => x.ToModel(new InvoiceListModel()))
            .ApplySort()
            .ToPagedModel();
    }

    public async Task<InvoiceModel> Get(Guid invoiceId)
    {
        var entity = await (await Visible())
            .Include(x => x.Facility)
            .Include(x => x.InvoiceLineList)
            .Include(x => x.InvoicePaymentList)
            .FirstOrDefaultAsync(x => x.Id == invoiceId)
            .ThrowIfNotFoundAsync(nameof(_context.Invoice));

        return entity.ToDetailModel();
    }

    public async Task<InvoiceModel> CreateDraft(CreateInvoiceDraftModel model)
    {
        model.Validate();
        await RequirePermission(PermissionConstants.InvoiceManage);

        var facility = await _context.Facility
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == model.FacilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        var built = await InvoiceBuilder.Build(_context, facility.Id, model.PeriodStart.ToDateOnly(), model.PeriodEnd.ToDateOnly());
        if (built.Lines.Count == 0)
            throw new RequestValidationException(nameof(model.PeriodStart), "There is nothing to invoice for that facility and period.");

        var invoice = new DbEntity.Invoice
        {
            FacilityId = facility.Id,
            PeriodStart = model.PeriodStart.ToDateOnly(),
            PeriodEnd = model.PeriodEnd.ToDateOnly(),
            Notes = model.Notes,
        };
        foreach (var line in built.Lines)
            invoice.InvoiceLineList.Add(line);

        _context.Invoice.Add(invoice);
        await _context.SaveChangesAsync();

        return await Get(invoice.Id);
    }

    public async Task<InvoiceModel> Rebuild(Guid invoiceId)
    {
        await RequirePermission(PermissionConstants.InvoiceManage);
        var invoice = await LoadTracked(invoiceId, InvoiceStatusConstants.Draft);

        var built = await InvoiceBuilder.Build(_context, invoice.FacilityId, invoice.PeriodStart, invoice.PeriodEnd);

        _context.InvoiceLine.RemoveRange(invoice.InvoiceLineList);
        invoice.InvoiceLineList.Clear();
        foreach (var line in built.Lines)
            invoice.InvoiceLineList.Add(line);

        await _context.SaveChangesAsync();
        return await Get(invoiceId);
    }

    public async Task DeleteDraft(Guid invoiceId)
    {
        await RequirePermission(PermissionConstants.InvoiceManage);
        var invoice = await LoadTracked(invoiceId, InvoiceStatusConstants.Draft);

        _context.InvoiceLine.RemoveRange(invoice.InvoiceLineList);
        _context.Invoice.Remove(invoice);
        await _context.SaveChangesAsync();
    }

    public async Task<InvoiceModel> Issue(Guid invoiceId, IssueInvoiceModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.InvoiceManage);
        var invoice = await LoadTracked(invoiceId, InvoiceStatusConstants.Draft);

        if (invoice.InvoiceLineList.Count == 0)
            throw new RequestValidationException(nameof(invoiceId), "An invoice with no lines cannot be issued.");

        // Issue exactly what was reviewed: if the world has moved on, rebuild and look again.
        var built = await InvoiceBuilder.Build(_context, invoice.FacilityId, invoice.PeriodStart, invoice.PeriodEnd);
        var stored = invoice.InvoiceLineList.OrderBy(x => x.SortOrder).Select(InvoiceBuilder.Signature).ToList();
        var fresh = built.Lines.Select(InvoiceBuilder.Signature).ToList();
        if (!stored.SequenceEqual(fresh))
            throw new RequestValidationException(nameof(invoiceId), "The draft is out of date (time was approved, corrected or invoiced since it was built). Rebuild it and review it before issuing.");

        var now = _dateService.CurrentDate;
        var today = now.ToLocalDate();
        var year = today.Year;
        var facility = await _context.Facility.AsNoTracking().FirstAsync(x => x.Id == invoice.FacilityId);

        var lockIds = invoice.InvoiceLineList
            .Where(x => x.Kind != InvoiceLineKindConstants.Adjustment && x.TimesheetId != null)
            .Select(x => x.TimesheetId!.Value)
            .Distinct()
            .ToList();
        var timesheets = await _context.Timesheet.Where(x => lockIds.Contains(x.Id)).ToListAsync();

        // The number is consumed and the invoice issued in one transaction: a failure rolls the counter back.
        await _numbers.EnsureYear(year);
        var relational = _context.Database.IsRelational();
        var transaction = relational ? await _context.Database.BeginTransactionAsync() : null;
        try
        {
            var number = await _numbers.Next(year);

            invoice.Status = InvoiceStatusConstants.Issued;
            invoice.InvoiceYear = year;
            invoice.InvoiceNumber = _numbers.Format(year, number);
            invoice.IssuedTimestamp = now;
            invoice.DueDate = today.PlusDays(facility.PaymentTermsDays).ToDateOnly();
            // The reminders start from where the invoice already is, so one due in two days is not reminded the moment it is issued.
            invoice.ReminderStage = InvoiceReminderStages.StageFor(today.ToDateOnly().DayNumber - invoice.DueDate.Value.DayNumber);

            foreach (var timesheet in timesheets)
            {
                timesheet.Status = TimesheetStatusConstants.Invoiced;
                timesheet.InvoiceId = invoice.Id;
            }

            RecordAudit(caller, AuditEntityKindConstants.Invoice, invoice.Id, AuditActionConstants.InvoiceIssued,
                $"Issued invoice {invoice.InvoiceNumber} for {AuditText.Money(invoice.InvoiceLineList.Sum(x => x.Amount))}.",
                [
                    new AuditChange("Status", "Draft", "Issued"),
                    new AuditChange("Invoice number", null, invoice.InvoiceNumber),
                    new AuditChange("Due date", null, AuditText.Date(invoice.DueDate)),
                    new AuditChange("Timesheets locked", null, timesheets.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
                ]);

            await _context.SaveChangesAsync();
            if (transaction is not null)
                await transaction.CommitAsync();
        }
        catch
        {
            if (transaction is not null)
                await transaction.RollbackAsync();
            throw;
        }
        finally
        {
            if (transaction is not null)
                await transaction.DisposeAsync();
        }

        await AttachPaymentLink(invoice, facility);

        if (model.EmailToBilling)
            await SendToBilling(invoice.Id);

        return await Get(invoiceId);
    }

    public async Task<InvoiceModel> Send(Guid invoiceId)
    {
        await RequirePermission(PermissionConstants.InvoiceManage);
        var invoice = await LoadTracked(invoiceId, InvoiceStatusConstants.Issued);

        if (invoice.PaymentUrl is null)
        {
            var facility = await _context.Facility.AsNoTracking().FirstAsync(x => x.Id == invoice.FacilityId);
            await AttachPaymentLink(invoice, facility);
        }

        if (await SendToBilling(invoiceId) == 0)
            throw new RequestValidationException(nameof(invoiceId), "The facility has no billing contact with an email address. Add one under Billing contacts and send again.");

        return await Get(invoiceId);
    }

    /// <summary>Makes the payment page. Best effort: an invoice without one is paid the usual way, so a provider failure never holds up issuing.</summary>
    private async Task AttachPaymentLink(DbEntity.Invoice invoice, DbEntity.Facility facility)
    {
        if (_paymentLinks is null)
            return;

        try
        {
            var amountDue = invoice.Total - invoice.PaidAmount;
            if (amountDue <= 0)
                return;

            var link = await _paymentLinks.Create(new PaymentLinkRequest(invoice.Id, invoice.InvoiceNumber!, facility.Name, amountDue, facility.BillingContactEmail));
            if (link is null)
                return;

            invoice.PaymentUrl = link.Url.Length > DbEntity.Invoice.MaxLengthValues.PaymentUrl ? null : link.Url;
            invoice.PaymentLinkId = link.Id.Length > DbEntity.Invoice.MaxLengthValues.ExternalId ? null : link.Id;
            await _context.SaveChangesAsync();
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "The payment page for invoice {Invoice} could not be made; it goes out without one.", invoice.InvoiceNumber);
        }
    }

    private async Task<int> SendToBilling(Guid invoiceId)
    {
        var count = await _mailer.Send(invoiceId, NotificationKindConstants.InvoiceIssued);
        if (count == 0)
            return 0;

        var invoice = await _context.Invoice.FirstAsync(x => x.Id == invoiceId);
        invoice.SentTimestamp = _dateService.CurrentDate;
        await _context.SaveChangesAsync();
        return count;
    }

    public async Task<InvoiceModel> Void(Guid invoiceId, VoidInvoiceModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.InvoiceManage);
        var invoice = await LoadTracked(invoiceId, InvoiceStatusConstants.Issued);

        if (invoice.PaidAmount > 0)
            throw new RequestValidationException(nameof(invoiceId), "The invoice has payments recorded. Delete the manual ones, or refund the card payments with the provider, before voiding it.");

        var timesheetIds = invoice.InvoiceLineList
            .Where(x => x.Kind != InvoiceLineKindConstants.Adjustment && x.TimesheetId != null)
            .Select(x => x.TimesheetId!.Value)
            .Distinct()
            .ToList();

        // A later invoice that corrects these timesheets is built on this one being issued.
        var dependent = await _context.InvoiceLine.AnyAsync(x =>
            x.Kind == InvoiceLineKindConstants.Adjustment && x.InvoiceId != invoiceId
            && x.TimesheetId != null && timesheetIds.Contains(x.TimesheetId.Value)
            && (x.Invoice.Status == InvoiceStatusConstants.Issued || x.Invoice.Status == InvoiceStatusConstants.Paid));
        if (dependent)
            throw new RequestValidationException(nameof(invoiceId), "A later invoice carries corrections to these timesheets. Void that invoice first.");

        var timesheets = await _context.Timesheet.Where(x => x.InvoiceId == invoiceId).ToListAsync();
        foreach (var timesheet in timesheets)
        {
            timesheet.Status = TimesheetStatusConstants.Approved;
            timesheet.InvoiceId = null;
        }

        invoice.Status = InvoiceStatusConstants.Void;
        invoice.VoidedTimestamp = _dateService.CurrentDate;
        invoice.VoidReason = model.Reason;

        RecordAudit(caller, AuditEntityKindConstants.Invoice, invoice.Id, AuditActionConstants.InvoiceVoided,
            $"Voided invoice {invoice.InvoiceNumber}: {model.Reason}",
            [
                new AuditChange("Status", "Issued", "Void"),
                new AuditChange("Void reason", null, model.Reason),
                new AuditChange("Timesheets released", null, timesheets.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            ]);

        await _context.SaveChangesAsync();
        return await Get(invoiceId);
    }

    public async Task<InvoiceModel> RecordPayment(Guid invoiceId, SaveInvoicePaymentModel model)
    {
        model.Validate();
        var caller = await RequirePermission(PermissionConstants.InvoiceManage);
        var invoice = await LoadTracked(invoiceId, InvoiceStatusConstants.Issued);

        var due = invoice.Total - invoice.PaidAmount;
        if (model.Amount > due)
            throw new RequestValidationException(nameof(model.Amount), $"That is more than the {due:N2} still due on the invoice.");
        if (model.ReceivedDate.ToDateOnly() > DateOnly.FromDateTime(_dateService.CurrentDate))
            throw new RequestValidationException(nameof(model.ReceivedDate), "A payment cannot be received in the future.");

        invoice.InvoicePaymentList.Add(new DbEntity.InvoicePayment
        {
            Amount = model.Amount,
            ReceivedDate = model.ReceivedDate.ToDateOnly(),
            Method = model.Method,
            Source = InvoicePaymentSourceConstants.Manual,
            Reference = string.IsNullOrWhiteSpace(model.Reference) ? null : model.Reference,
            RecordedByName = caller.DisplayName,
        });

        RecordAudit(caller, AuditEntityKindConstants.Invoice, invoice.Id, AuditActionConstants.PaymentRecorded,
            $"Recorded a {AuditText.Money(model.Amount)} payment received {AuditText.Date(model.ReceivedDate.ToDateOnly())} by {AuditText.Enum(model.Method)}"
            + (string.IsNullOrWhiteSpace(model.Reference) ? "." : $" ({model.Reference})."),
            [
                new AuditChange("Amount", null, AuditText.Money(model.Amount)),
                new AuditChange("Received", null, AuditText.Date(model.ReceivedDate.ToDateOnly())),
                new AuditChange("Method", null, AuditText.Enum(model.Method)),
                new AuditChange("Reference", null, string.IsNullOrWhiteSpace(model.Reference) ? null : model.Reference),
            ]);

        ApplyPayments(invoice, invoice.PaidAmount + model.Amount);
        await _context.SaveChangesAsync();
        return await Get(invoiceId);
    }

    public async Task<InvoiceModel> DeletePayment(Guid invoiceId, Guid paymentId)
    {
        var caller = await RequirePermission(PermissionConstants.InvoiceManage);
        var invoice = await _context.Invoice
            .Include(x => x.InvoicePaymentList)
            .FirstOrDefaultAsync(x => x.Id == invoiceId)
            .ThrowIfNotFoundAsync(nameof(_context.Invoice));

        var payment = invoice.InvoicePaymentList.FirstOrDefault(x => x.Id == paymentId)
            ?? throw new EntityNotFoundException(nameof(_context.InvoicePayment));
        if (payment.Source != InvoicePaymentSourceConstants.Manual)
            throw new RequestValidationException(nameof(paymentId), "A payment the provider reported cannot be deleted. Refund it with the provider.");
        if (payment.AccountingExternalId is not null)
            throw new RequestValidationException(nameof(paymentId), "The payment has already been sent to the accounting system. Reverse it there.");

        RecordAudit(caller, AuditEntityKindConstants.Invoice, invoice.Id, AuditActionConstants.PaymentDeleted,
            $"Deleted a {AuditText.Money(payment.Amount)} payment received {AuditText.Date(payment.ReceivedDate)} from invoice {invoice.InvoiceNumber}.",
            [
                new AuditChange("Amount", AuditText.Money(payment.Amount), null),
                new AuditChange("Received", AuditText.Date(payment.ReceivedDate), null),
                new AuditChange("Method", AuditText.Enum(payment.Method), null),
                new AuditChange("Reference", payment.Reference, null),
            ]);

        invoice.InvoicePaymentList.Remove(payment);
        _context.InvoicePayment.Remove(payment);
        ApplyPayments(invoice, invoice.PaidAmount - payment.Amount);
        await _context.SaveChangesAsync();
        return await Get(invoiceId);
    }

    /// <summary>Sets what has been received and moves the invoice between Issued and Paid to match.</summary>
    internal void ApplyPayments(DbEntity.Invoice invoice, decimal paidAmount)
        => InvoicePayments.Apply(invoice, paidAmount, _dateService.CurrentDate);

    public async Task<AccountingExportModel> GetAccountingExport(AccountingExportQueryModel query)
    {
        query.Validate();
        await RequirePermission(PermissionConstants.InvoiceManage);

        var from = query.From.ToDateOnly();
        var to = query.To.ToDateOnly();
        var invoices = await _context.Invoice.AsNoTracking()
            .Include(x => x.Facility)
            .Include(x => x.InvoiceLineList)
            .Include(x => x.InvoicePaymentList)
            .Where(x => (x.Status == InvoiceStatusConstants.Issued || x.Status == InvoiceStatusConstants.Paid)
                && x.IssuedTimestamp != null
                && DateOnly.FromDateTime(x.IssuedTimestamp.Value) >= from && DateOnly.FromDateTime(x.IssuedTimestamp.Value) <= to)
            .OrderBy(x => x.InvoiceYear).ThenBy(x => x.InvoiceNumber)
            .ToListAsync();

        var file = AccountingFiles.Build(query.Format, invoices, from, to);
        return new AccountingExportModel { FileName = file.FileName, Content = file.Content, InvoiceCount = invoices.Count };
    }

    public async Task<InvoicePdfModel> GetPdf(Guid invoiceId)
    {
        var model = await Get(invoiceId);
        var facility = await _context.Facility.AsNoTracking().FirstAsync(x => x.Id == model.FacilityId);

        var bytes = _renderer.Render(model, facility.ToModel());
        var name = model.InvoiceNumber ?? $"draft-{model.InvoiceId:N}";

        return new InvoicePdfModel { FileName = $"{name}.pdf", Content = bytes };
    }

    public async Task<InvoiceLineSourceModel> GetLineSource(Guid invoiceId, Guid invoiceLineId)
    {
        var caller = await RequirePermission(PermissionConstants.InvoiceView);
        var invoice = await (await Visible())
            .Include(x => x.InvoiceLineList)
            .FirstOrDefaultAsync(x => x.Id == invoiceId)
            .ThrowIfNotFoundAsync(nameof(_context.Invoice));

        var line = invoice.InvoiceLineList.FirstOrDefault(x => x.Id == invoiceLineId)
            ?? throw new EntityNotFoundException(nameof(_context.InvoiceLine));

        return await InvoiceLineSources.Build(_context, line, RolePermissions.Has(caller.Role, PermissionConstants.AuditView));
    }

    /// <summary>Invoices the caller may see (no tracking).</summary>
    private async Task<IQueryable<DbEntity.Invoice>> Visible()
    {
        var caller = await RequirePermission(PermissionConstants.InvoiceView);
        var query = _context.Invoice.AsNoTracking();

        if (RolePermissions.IsStaff(caller.Role))
            return query;

        var facilityIds = await GetCallerFacilityIds();
        return query.Where(x => x.Status != InvoiceStatusConstants.Draft && facilityIds.Contains(x.FacilityId));
    }

    private async Task<DbEntity.Invoice> LoadTracked(Guid invoiceId, InvoiceStatusConstants expected)
    {
        var invoice = await _context.Invoice
            .Include(x => x.InvoiceLineList)
            .FirstOrDefaultAsync(x => x.Id == invoiceId)
            .ThrowIfNotFoundAsync(nameof(_context.Invoice));

        if (invoice.Status != expected)
            throw new RequestValidationException(nameof(invoiceId), $"The invoice is {invoice.Status}; this needs a {expected} invoice.");

        return invoice;
    }
}
