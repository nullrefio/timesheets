using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Queries;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Timesheet.Models;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Approving or rejecting a submitted timesheet while signed in")]
public class TimesheetApprovalController : AppControllerBase
{
    public TimesheetApprovalController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{TimesheetController.ControllerMainPath}/{{timesheetId:guid}}/approval";
    internal const string ApprovePath = "approve";
    internal const string RejectPath = "reject";
    internal const string RemindPath = "remind";
    internal const string EventPath = "event";

    [HttpGet(EventPath)]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "List the approval history of a timesheet")]
    public async Task<ActionResult<List<ApprovalEventModel>>> GetEvents([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new ListEventsApprovalQuery(timesheetId)));

    [HttpPost(ApprovePath)]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Approve a submitted timesheet (the typed name is required when the facility asks approvers to sign)")]
    public async Task<ActionResult<TimesheetModel>> ExecuteApprove([FromRoute, Required] Guid timesheetId, [FromBody, Required] ApproveTimesheetModel model)
        => Ok(await _mediator.Send(new ApproveApprovalCommand(timesheetId, model)));

    [HttpPost(RejectPath)]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Reject a submitted timesheet, with a reason")]
    public async Task<ActionResult<TimesheetModel>> ExecuteReject([FromRoute, Required] Guid timesheetId, [FromBody, Required] RejectModel model)
        => Ok(await _mediator.Send(new RejectApprovalCommand(timesheetId, model)));

    [HttpPost(RemindPath)]
    [HasPermission(PermissionConstants.TimesheetView)]
    [SwaggerOperation(Summary = "Send the facility's approvers a reminder for a submitted timesheet")]
    public async Task<ActionResult<TimesheetModel>> ExecuteRemind([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new RemindApprovalCommand(timesheetId)));
}
