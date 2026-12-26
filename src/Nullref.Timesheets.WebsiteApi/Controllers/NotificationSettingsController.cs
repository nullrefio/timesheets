using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The signed-in person's mobile number, text consent and email/text choices")]
public class NotificationSettingsController : AppControllerBase
{
    public NotificationSettingsController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "notification-settings";

    [HttpGet]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Get the caller's notification settings")]
    public async Task<ActionResult<NotificationSettingsModel>> GetNotificationSettings()
        => Ok(await _mediator.Send(new FindNotificationSettingsQuery()));

    [HttpPut]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Update the caller's number, text consent and per-kind choices")]
    public async Task<ActionResult<NotificationSettingsModel>> UpdateNotificationSettings([FromBody, Required] UpdateNotificationSettingsModel model)
        => Ok(await _mediator.Send(new UpdateNotificationSettingsCommand(model)));
}
