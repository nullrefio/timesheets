using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.PayCalculation.Queries;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Queries;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Weekly timesheets")]
public class TimesheetController : AppControllerBase
{
    public TimesheetController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "timesheet";
    internal const string SubmitPath = "submit";
    internal const string PayPath = "pay";
    internal const string PdfPath = "pdf";
    internal const string BoardPath = "board";

    [HttpGet]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Page through the timesheets the caller may see")]
    public async Task<ActionResult<PaginatedResponseModel<TimesheetListModel>>> GetTimesheets([FromQuery, Required] TimesheetQueryModel query)
        => Ok(await _mediator.Send(new ListTimesheetQuery(query)));

    [HttpGet(BoardPath)]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Each status with its count and totals and its first cards, under the same filters as the list")]
    public async Task<ActionResult<TimesheetBoardModel>> GetBoard([FromQuery, Required] TimesheetBoardQueryModel query)
        => Ok(await _mediator.Send(new BoardTimesheetQuery(query)));

    [HttpGet($"{{{nameof(timesheetId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Get a timesheet with its entries")]
    public async Task<ActionResult<TimesheetModel>> GetTimesheet([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new FindTimesheetQuery(timesheetId)));

    [HttpPost]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Open the clinician's timesheet for an assignment and week (created on first use)")]
    public async Task<ActionResult<TimesheetModel>> ExecuteOpen([FromBody, Required] OpenTimesheetModel model)
        => Ok(await _mediator.Send(new OpenTimesheetCommand(model)));

    [HttpPost($"{{{nameof(timesheetId)}:guid}}/{SubmitPath}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Submit a timesheet for approval, certifying it with the clinician's typed name")]
    public async Task<ActionResult<TimesheetModel>> ExecuteSubmit([FromRoute, Required] Guid timesheetId, [FromBody, Required] SubmitTimesheetModel model)
        => Ok(await _mediator.Send(new SubmitTimesheetCommand(timesheetId, model)));

    [HttpGet($"{{{nameof(timesheetId)}:guid}}/{PdfPath}")]
    [Produces("application/pdf")]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Download the timesheet backup PDF: shifts, expenses, signatures and approval trail")]
    public async Task<ActionResult> GetFileBackupPdf([FromRoute, Required] Guid timesheetId)
    {
        var pdf = await _mediator.Send(new GetPdfTimesheetBackupQuery(timesheetId));
        return File(pdf.Content, "application/pdf", pdf.FileName);
    }

    [HttpGet($"{{{nameof(timesheetId)}:guid}}/{PayPath}")]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Get the calculated pay and bill lines for a timesheet (rates are hidden by permission)")]
    public async Task<ActionResult<TimesheetPayModel>> GetPay([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new GetPayTimesheetPayQuery(timesheetId)));
}
