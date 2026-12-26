using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The in-app inbox: every email and text the system sent the signed-in person")]
public class MessageController : AppControllerBase
{
    public MessageController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "message";
    internal const string UnreadCountPath = "unread-count";
    internal const string ReadPath = "read";

    [HttpGet]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Page through the caller's messages (everyone's, for an Admin, with AllRecipients)")]
    public async Task<ActionResult<PaginatedResponseModel<MessageModel>>> GetMessages([FromQuery, Required] MessageQueryModel query)
        => Ok(await _mediator.Send(new ListMessageQuery(query)));

    [HttpGet(UnreadCountPath)]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "How many unread messages the caller has")]
    public async Task<ActionResult<UnreadMessageCountModel>> GetUnreadCount()
        => Ok(await _mediator.Send(new CountMessageQuery()));

    [HttpGet($"{{{nameof(messageId)}:guid}}")]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Get one message with its body (its recipient, or an Admin)")]
    public async Task<ActionResult<MessageDetailModel>> GetMessage([FromRoute, Required] Guid messageId)
        => Ok(await _mediator.Send(new FindMessageQuery(messageId)));

    [HttpPut($"{{{nameof(messageId)}:guid}}/{ReadPath}")]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Mark the caller's message as read")]
    public async Task<ActionResult<MessageModel>> UpdateRead([FromRoute, Required] Guid messageId)
        => Ok(await _mediator.Send(new MarkReadMessageCommand(messageId)));
}
