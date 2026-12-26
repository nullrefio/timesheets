using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Whole-week changes on a draft or rejected timesheet: the week grid's save and copy last week")]
public class TimesheetBulkController : AppControllerBase
{
    public TimesheetBulkController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{TimesheetController.ControllerMainPath}/{{timesheetId:guid}}";

    [HttpPost("entries/bulk")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Add, change and delete shifts in one all-or-nothing save")]
    public async Task<ActionResult<BulkShiftEntryResultModel>> UpdateEntries([FromRoute, Required] Guid timesheetId, [FromBody, Required] SaveShiftEntriesModel model)
        => Ok(await _mediator.Send(new BulkShiftEntryCommand(timesheetId, model)));

    [HttpPost("copy-previous")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Copy last week's shifts onto this week")]
    public async Task<ActionResult<CopyPreviousResultModel>> ExecuteCopyPrevious([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new CopyPreviousShiftEntryCommand(timesheetId)));
}
