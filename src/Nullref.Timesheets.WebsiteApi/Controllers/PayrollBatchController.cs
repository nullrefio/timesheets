using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Layouts;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayrollBatch.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Payroll batches: the pay-period export to the payroll provider")]
public class PayrollBatchController : AppControllerBase
{
    public PayrollBatchController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "payroll-batch";
    internal const string RebuildPath = "rebuild";
    internal const string ExportPath = "export";
    internal const string CsvPath = "csv";
    internal const string PreviewPath = "preview";
    internal const string LayoutPath = "layout";
    internal const string LinePath = "line";

    [HttpGet]
    [HasPermission(PermissionConstants.PayrollView)]
    [SwaggerOperation(Summary = "Page through the payroll batches")]
    public async Task<ActionResult<PaginatedResponseModel<PayrollBatchListModel>>> GetPayrollBatches([FromQuery, Required] PayrollBatchQueryModel query)
        => Ok(await _mediator.Send(new ListPayrollBatchQuery(query)));

    [HttpGet($"{{{nameof(payrollBatchId)}:guid}}")]
    [HasPermission(PermissionConstants.PayrollView)]
    [SwaggerOperation(Summary = "Get a payroll batch (its lines are paged: GET payroll-batch/{id}/line)")]
    public async Task<ActionResult<PayrollBatchModel>> GetPayrollBatch([FromRoute, Required] Guid payrollBatchId)
        => Ok(await _mediator.Send(new FindPayrollBatchQuery(payrollBatchId)));

    [HttpGet($"{{{nameof(payrollBatchId)}:guid}}/{LinePath}")]
    [HasPermission(PermissionConstants.PayrollView)]
    [SwaggerOperation(Summary = "Page through a payroll batch's lines, in export order")]
    public async Task<ActionResult<PaginatedResponseModel<PayrollBatchLineModel>>> GetPayrollBatchLines([FromRoute, Required] Guid payrollBatchId, [FromQuery, Required] PayrollBatchLineQueryModel query)
        => Ok(await _mediator.Send(new ListLinesPayrollBatchQuery(payrollBatchId, query)));

    [HttpPost]
    [HasPermission(PermissionConstants.PayrollManage)]
    [SwaggerOperation(Summary = "Build a draft batch for a pay period")]
    public async Task<ActionResult<PayrollBatchModel>> CreatePayrollBatch([FromBody, Required] CreatePayrollBatchModel model)
        => CreatedModel(await _mediator.Send(new CreateDraftPayrollBatchCommand(model)));

    [HttpPost($"{{{nameof(payrollBatchId)}:guid}}/{RebuildPath}")]
    [HasPermission(PermissionConstants.PayrollManage)]
    [SwaggerOperation(Summary = "Rebuild a draft batch from the current approved time")]
    public async Task<ActionResult<PayrollBatchModel>> ExecuteRebuild([FromRoute, Required] Guid payrollBatchId)
        => Ok(await _mediator.Send(new RebuildPayrollBatchCommand(payrollBatchId)));

    [HttpDelete($"{{{nameof(payrollBatchId)}:guid}}")]
    [HasPermission(PermissionConstants.PayrollManage)]
    [SwaggerOperation(Summary = "Delete a draft batch")]
    public async Task<ActionResult> DeletePayrollBatch([FromRoute, Required] Guid payrollBatchId)
    {
        await _mediator.Send(new DeleteDraftPayrollBatchCommand(payrollBatchId));
        return NoContent();
    }

    [HttpPost($"{{{nameof(payrollBatchId)}:guid}}/{ExportPath}")]
    [HasPermission(PermissionConstants.PayrollManage)]
    [SwaggerOperation(Summary = "Export a draft batch: puts its timesheets in this batch and no other")]
    public async Task<ActionResult<PayrollBatchModel>> ExecuteExport([FromRoute, Required] Guid payrollBatchId, [FromQuery] string? layout)
        => Ok(await _mediator.Send(new ExportPayrollBatchCommand(payrollBatchId, layout ?? PayrollExportLayouts.Generic)));

    [HttpGet($"{{{nameof(payrollBatchId)}:guid}}/{CsvPath}")]
    [Produces("text/csv")]
    [HasPermission(PermissionConstants.PayrollView)]
    [SwaggerOperation(Summary = "Download the batch as a payroll CSV in the chosen layout (the generic one when none is given)")]
    public async Task<ActionResult> GetFileCsv([FromRoute, Required] Guid payrollBatchId, [FromQuery] string? layout)
    {
        var csv = await _mediator.Send(new GetCsvPayrollBatchQuery(payrollBatchId, layout ?? PayrollExportLayouts.Generic));
        return File(csv.Content, "text/csv", csv.FileName);
    }

    [HttpGet(LayoutPath)]
    [HasPermission(PermissionConstants.PayrollView)]
    [SwaggerOperation(Summary = "List the layouts a batch can be exported in")]
    public async Task<ActionResult<List<PayrollLayoutModel>>> GetPayrollLayouts()
        => Ok(await _mediator.Send(new ListLayoutsPayrollBatchQuery()));

    [HttpGet($"{{{nameof(payrollBatchId)}:guid}}/{PreviewPath}")]
    [HasPermission(PermissionConstants.PayrollView)]
    [SwaggerOperation(Summary = "Preview the first rows of the batch in a layout, with anything that stops it being exported")]
    public async Task<ActionResult<PayrollExportPreviewModel>> GetPayrollPreview([FromRoute, Required] Guid payrollBatchId, [FromQuery] string? layout)
        => Ok(await _mediator.Send(new GetPreviewPayrollBatchQuery(payrollBatchId, layout ?? PayrollExportLayouts.Generic)));
}
