using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Services;

public interface ITimesheetBackupService
{
    /// <summary>One timesheet's backup PDF.</summary>
    [QueryMethod]
    Task<TimesheetBackupPdfModel> GetPdf(Guid timesheetId);

    /// <summary>The backup PDF of every timesheet on an invoice, one section each.</summary>
    [QueryMethod]
    Task<TimesheetBackupPdfModel> GetInvoicePdf(Guid invoiceId);
}

/// <summary>
/// The timesheet backup PDF: entries, expenses, signatures and the approval trail. Anyone who can see a timesheet can download its
/// backup; the invoice backup needs <c>InvoiceView</c>. Amounts are what the facility is billed for callers who may see bill rates,
/// otherwise what the clinician claimed. No rate ever appears.
/// </summary>
[ScopedLifetime]
public class TimesheetBackupService : ServiceBase, ITimesheetBackupService
{
    private readonly ITimesheetBackupPdfRenderer _renderer;
    private readonly ITimesheetBackupAttachments _attachments;

    public TimesheetBackupService(IServiceConfiguration serviceConfiguration, ITimesheetBackupPdfRenderer renderer, ITimesheetBackupAttachments attachments)
        : base(serviceConfiguration)
    {
        _renderer = renderer.ThrowIfArgumentNull();
        _attachments = attachments.ThrowIfArgumentNull();
    }

    public async Task<TimesheetBackupPdfModel> GetPdf(Guid timesheetId)
    {
        var caller = await GetCaller();
        var visible = await (await VisibleTimesheets()).AnyAsync(x => x.Id == timesheetId);
        if (!visible)
            throw new EntityNotFoundException(nameof(_context.Timesheet));

        var sheets = await TimesheetBackupBuilder.Build(_context, [timesheetId], RolePermissions.Has(caller.Role, PermissionConstants.BillRateView));
        var one = sheets[0];
        return new TimesheetBackupPdfModel
        {
            FileName = $"timesheet-{one.Clinician.Replace(' ', '-')}-{one.WeekStart:yyyy-MM-dd}.pdf",
            Content = _renderer.Render($"Timesheet backup, {one.Clinician}, week of {one.WeekStart:yyyy-MM-dd}", sheets),
        };
    }

    public async Task<TimesheetBackupPdfModel> GetInvoicePdf(Guid invoiceId)
    {
        var caller = await RequirePermission(PermissionConstants.InvoiceView);

        // The same scoping as the invoice itself: staff see all, facility users their facilities' issued invoices.
        var query = _context.Invoice.AsNoTracking().Where(x => x.Id == invoiceId);
        if (!RolePermissions.IsStaff(caller.Role))
        {
            var facilityIds = await GetCallerFacilityIds();
            query = query.Where(x => x.Status != InvoiceStatusConstants.Draft && facilityIds.Contains(x.FacilityId));
        }

        if (!await query.AnyAsync())
            throw new EntityNotFoundException(nameof(_context.Invoice));

        return await _attachments.ForInvoice(invoiceId, RolePermissions.Has(caller.Role, PermissionConstants.BillRateView))
            ?? throw new EntityNotFoundException(nameof(_context.Invoice));
    }
}
