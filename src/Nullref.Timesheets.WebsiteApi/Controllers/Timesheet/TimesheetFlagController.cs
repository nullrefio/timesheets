using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Flag.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Unusual things about a timesheet for the approver or staff to look at")]
public class TimesheetFlagController : AppControllerBase
{
    public TimesheetFlagController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{TimesheetController.ControllerMainPath}/{{timesheetId:guid}}/flag";

    [HttpGet]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "List the flags on a timesheet, most serious first")]
    public async Task<ActionResult<List<TimesheetFlagModel>>> GetFlags([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new ListFlagQuery(timesheetId)));

    [HttpPost("{flagId:guid}/acknowledge")]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Say you have looked at a flag, with an optional note")]
    public async Task<ActionResult<TimesheetFlagModel>> ExecuteAcknowledgeFlag(
        [FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid flagId, [FromBody, Required] SaveFlagAcknowledgementModel model)
        => Ok(await _mediator.Send(new AcknowledgeFlagCommand(timesheetId, flagId, model)));
}
