using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The emails and texts sent about a timesheet")]
public class TimesheetMessageController : AppControllerBase
{
    public TimesheetMessageController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{TimesheetController.ControllerMainPath}/{{timesheetId:guid}}/message";

    [HttpGet]
    [HasPermission(PermissionConstants.TimesheetView)]
    [SwaggerOperation(Summary = "List the messages sent about a timesheet (requests, reminders, decisions), without bodies")]
    public async Task<ActionResult<List<MessageModel>>> GetMessages([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new ListForTimesheetMessageQuery(timesheetId)));
}
