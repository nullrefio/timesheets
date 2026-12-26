using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Queries;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Invoices to facilities")]
public class InvoiceController : AppControllerBase
{
    public InvoiceController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "invoice";
    internal const string RebuildPath = "rebuild";
    internal const string IssuePath = "issue";
    internal const string VoidPath = "void";
    internal const string SendPath = "send";
    internal const string PaymentPath = "payment";
    internal const string AccountingExportPath = "accounting-export";
    internal const string PdfPath = "pdf";
    internal const string BackupPdfPath = "backup-pdf";
    internal const string LinePath = "line";
    internal const string SourcePath = "source";

    [HttpGet]
    [HasPermission(PermissionConstants.InvoiceView)]
    [SwaggerOperation(Summary = "Page through the invoices the caller may see")]
    public async Task<ActionResult<PaginatedResponseModel<InvoiceListModel>>> GetInvoices([FromQuery, Required] InvoiceQueryModel query)
        => Ok(await _mediator.Send(new ListInvoiceQuery(query)));

    [HttpGet($"{{{nameof(invoiceId)}:guid}}")]
    [HasPermission(PermissionConstants.InvoiceView)]
    [SwaggerOperation(Summary = "Get an invoice with its lines")]
    public async Task<ActionResult<InvoiceModel>> GetInvoice([FromRoute, Required] Guid invoiceId)
        => Ok(await _mediator.Send(new FindInvoiceQuery(invoiceId)));

    [HttpPost]
    [HasPermission(PermissionConstants.InvoiceManage)]
    [SwaggerOperation(Summary = "Build a draft invoice for a facility and period")]
    public async Task<ActionResult<InvoiceModel>> CreateInvoice([FromBody, Required] CreateInvoiceDraftModel model)
        => CreatedModel(await _mediator.Send(new CreateDraftInvoiceCommand(model)));

    [HttpPost($"{{{nameof(invoiceId)}:guid}}/{RebuildPath}")]
    [HasPermission(PermissionConstants.InvoiceManage)]
    [SwaggerOperation(Summary = "Rebuild a draft from the current approved time")]
    public async Task<ActionResult<InvoiceModel>> ExecuteRebuild([FromRoute, Required] Guid invoiceId)
        => Ok(await _mediator.Send(new RebuildInvoiceCommand(invoiceId)));

    [HttpDelete($"{{{nameof(invoiceId)}:guid}}")]
    [HasPermission(PermissionConstants.InvoiceManage)]
    [SwaggerOperation(Summary = "Delete a draft invoice")]
    public async Task<ActionResult> DeleteInvoice([FromRoute, Required] Guid invoiceId)
    {
        await _mediator.Send(new DeleteDraftInvoiceCommand(invoiceId));
        return NoContent();
    }

    [HttpPost($"{{{nameof(invoiceId)}:guid}}/{IssuePath}")]
    [HasPermission(PermissionConstants.InvoiceManage)]
    [SwaggerOperation(Summary = "Issue a draft: assigns the number, locks its timesheets, makes the payment page and (unless told not to) emails the billing contacts")]
    public async Task<ActionResult<InvoiceModel>> ExecuteIssue([FromRoute, Required] Guid invoiceId, [FromBody] IssueInvoiceModel? model = null)
        => Ok(await _mediator.Send(new IssueInvoiceCommand(invoiceId, model ?? new IssueInvoiceModel())));

    [HttpPost($"{{{nameof(invoiceId)}:guid}}/{SendPath}")]
    [HasPermission(PermissionConstants.InvoiceManage)]
    [SwaggerOperation(Summary = "Email an issued invoice, its PDF and the timesheet backups to the billing contacts again")]
    public async Task<ActionResult<InvoiceModel>> ExecuteSend([FromRoute, Required] Guid invoiceId)
        => Ok(await _mediator.Send(new SendInvoiceCommand(invoiceId)));

    [HttpPost($"{{{nameof(invoiceId)}:guid}}/{VoidPath}")]
    [HasPermission(PermissionConstants.InvoiceManage)]
    [SwaggerOperation(Summary = "Void an issued invoice, with a reason; its timesheets become invoiceable again")]
    public async Task<ActionResult<InvoiceModel>> ExecuteVoid([FromRoute, Required] Guid invoiceId, [FromBody, Required] VoidInvoiceModel model)
        => Ok(await _mediator.Send(new VoidInvoiceCommand(invoiceId, model)));

    [HttpPost($"{{{nameof(invoiceId)}:guid}}/{PaymentPath}")]
    [HasPermission(PermissionConstants.InvoiceManage)]
    [SwaggerOperation(Summary = "Record a payment received by check, ACH, wire or card; the invoice is Paid once the payments cover its total")]
    public async Task<ActionResult<InvoiceModel>> CreatePayment([FromRoute, Required] Guid invoiceId, [FromBody, Required] SaveInvoicePaymentModel model)
        => CreatedModel(await _mediator.Send(new RecordPaymentInvoiceCommand(invoiceId, model)));

    [HttpDelete($"{{{nameof(invoiceId)}:guid}}/{PaymentPath}/{{{nameof(paymentId)}:guid}}")]
    [HasPermission(PermissionConstants.InvoiceManage)]
    [SwaggerOperation(Summary = "Delete a payment that was recorded by hand (a card or ACH payment from the provider cannot be deleted)")]
    public async Task<ActionResult<InvoiceModel>> DeletePayment([FromRoute, Required] Guid invoiceId, [FromRoute, Required] Guid paymentId)
        => Ok(await _mediator.Send(new DeletePaymentInvoiceCommand(invoiceId, paymentId)));

    [HttpGet(AccountingExportPath)]
    [HasPermission(PermissionConstants.InvoiceManage)]
    [SwaggerOperation(Summary = "Download the invoices issued in a date range as a QuickBooks Online CSV or a QuickBooks Desktop IIF file")]
    public async Task<ActionResult> GetFileAccountingExport([FromQuery, Required] AccountingExportQueryModel query)
    {
        var file = await _mediator.Send(new GetAccountingExportInvoiceQuery(query));
        return File(file.Content, query.Format == AccountingExportFormatConstants.QuickBooksDesktopIif ? "application/octet-stream" : "text/csv", file.FileName);
    }

    [HttpGet($"{{{nameof(invoiceId)}:guid}}/{LinePath}/{{{nameof(invoiceLineId)}:guid}}/{SourcePath}")]
    [HasPermission(PermissionConstants.InvoiceView)]
    [SwaggerOperation(Summary = "Where an invoice line came from: its timesheet, shifts, rate, overtime rule and approval")]
    public async Task<ActionResult<InvoiceLineSourceModel>> GetLineSource([FromRoute, Required] Guid invoiceId, [FromRoute, Required] Guid invoiceLineId)
        => Ok(await _mediator.Send(new GetLineSourceInvoiceQuery(invoiceId, invoiceLineId)));

    [HttpGet($"{{{nameof(invoiceId)}:guid}}/{PdfPath}")]
    [Produces("application/pdf")]
    [HasPermission(PermissionConstants.InvoiceView)]
    [SwaggerOperation(Summary = "Download the invoice as a PDF (a draft is watermarked by its file name)")]
    public async Task<ActionResult> GetFilePdf([FromRoute, Required] Guid invoiceId)
    {
        var pdf = await _mediator.Send(new GetPdfInvoiceQuery(invoiceId));
        return File(pdf.Content, "application/pdf", pdf.FileName);
    }

    [HttpGet($"{{{nameof(invoiceId)}:guid}}/{BackupPdfPath}")]
    [Produces("application/pdf")]
    [HasPermission(PermissionConstants.InvoiceView)]
    [SwaggerOperation(Summary = "Download the backup PDF of every timesheet on the invoice")]
    public async Task<ActionResult> GetFileBackupPdf([FromRoute, Required] Guid invoiceId)
    {
        var pdf = await _mediator.Send(new GetInvoicePdfTimesheetBackupQuery(invoiceId));
        return File(pdf.Content, "application/pdf", pdf.FileName);
    }
}
