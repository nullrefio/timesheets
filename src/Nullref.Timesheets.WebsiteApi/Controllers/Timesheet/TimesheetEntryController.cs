using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Shift entries on a draft or rejected timesheet")]
public class TimesheetEntryController : AppControllerBase
{
    public TimesheetEntryController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{TimesheetController.ControllerMainPath}/{{timesheetId:guid}}/entry";

    [HttpPost]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Add a shift entry")]
    public async Task<ActionResult<ShiftEntryModel>> CreateEntry([FromRoute, Required] Guid timesheetId, [FromBody, Required] SaveShiftEntryModel model)
        => CreatedModel(await _mediator.Send(new AddShiftEntryCommand(timesheetId, model)));

    [HttpPut($"{{{nameof(shiftEntryId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Update a shift entry")]
    public async Task<ActionResult<ShiftEntryModel>> UpdateEntry([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid shiftEntryId, [FromBody, Required] SaveShiftEntryModel model)
        => Ok(await _mediator.Send(new UpdateShiftEntryCommand(timesheetId, shiftEntryId, model)));

    [HttpDelete($"{{{nameof(shiftEntryId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Delete a shift entry")]
    public async Task<ActionResult> DeleteEntry([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid shiftEntryId)
    {
        await _mediator.Send(new DeleteShiftEntryCommand(timesheetId, shiftEntryId));
        return NoContent();
    }
}
