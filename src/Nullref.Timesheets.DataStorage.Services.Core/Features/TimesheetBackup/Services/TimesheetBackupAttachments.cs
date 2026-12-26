using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Services;

/// <summary>Renders the backup PDF of an invoice with no caller, for the email that carries it. Internal: not an API operation, no permission check.</summary>
public interface ITimesheetBackupAttachments
{
    /// <param name="invoiceId">The invoice.</param>
    /// <param name="billAmounts">True prints what the facility is billed for each expense.</param>
    /// <returns>The PDF, or null when the invoice does not exist.</returns>
    Task<TimesheetBackupPdfModel?> ForInvoice(Guid invoiceId, bool billAmounts = true);
}

[ScopedLifetime]
public class TimesheetBackupAttachments : ServiceBase, ITimesheetBackupAttachments
{
    private readonly ITimesheetBackupPdfRenderer _renderer;

    public TimesheetBackupAttachments(IServiceConfiguration serviceConfiguration, ITimesheetBackupPdfRenderer renderer)
        : base(serviceConfiguration)
    {
        _renderer = renderer.ThrowIfArgumentNull();
    }

    public async Task<TimesheetBackupPdfModel?> ForInvoice(Guid invoiceId, bool billAmounts = true)
    {
        var invoice = await _context.Invoice.AsNoTracking().FirstOrDefaultAsync(x => x.Id == invoiceId);
        if (invoice is null)
            return null;

        var ids = await _context.InvoiceLine.AsNoTracking()
            .Where(x => x.InvoiceId == invoiceId && x.TimesheetId != null)
            .Select(x => x.TimesheetId!.Value)
            .Distinct()
            .ToListAsync();

        var sheets = await TimesheetBackupBuilder.Build(_context, ids, billAmounts);
        var name = invoice.InvoiceNumber ?? $"draft-{invoice.Id:N}";
        return new TimesheetBackupPdfModel
        {
            FileName = $"{name}-timesheet-backup.pdf",
            Content = _renderer.Render($"Timesheet backup for invoice {name}", sheets),
        };
    }
}
