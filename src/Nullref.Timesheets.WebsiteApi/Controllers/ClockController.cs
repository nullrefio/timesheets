using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clock.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The clinician's time clock")]
public class ClockController : AppControllerBase
{
    public ClockController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "clock";

    [HttpGet]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Whether the caller is clocked in, since when, and which assignments can be clocked in to today")]
    public async Task<ActionResult<ClockStatusModel>> GetClock()
        => Ok(await _mediator.Send(new StatusClockQuery()));

    [HttpPost("punch")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Clock in, start or end a break, or clock out (which creates the shift)")]
    public async Task<ActionResult<ClockStatusModel>> CreatePunch([FromBody, Required] SaveClockPunchModel model)
        => Ok(await _mediator.Send(new PunchClockCommand(model)));

    [HttpDelete]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Discard the open clock session (a forgotten clock-in) without making a shift")]
    public async Task<ActionResult<ClockStatusModel>> DeleteClock()
        => Ok(await _mediator.Send(new DiscardClockCommand()));

    [HttpGet("timesheet/{timesheetId:guid}")]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "List the clock punches of a timesheet's week, with where each was made")]
    public async Task<ActionResult<List<ClockPunchModel>>> GetTimesheetPunches([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new ListPunchesClockQuery(timesheetId)));
}
