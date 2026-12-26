using Nullref.Timesheets.DataStorage.Services.Core.Features.MessageSample.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.MessageSample.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The sample messages the public site shows, built from the real message templates")]
public class MessageSampleController : AppControllerBase
{
    public MessageSampleController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "message-sample";

    [HttpGet]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "List the sample messages with demonstration values (public: the home page shows them)")]
    public async Task<ActionResult<List<MessageSampleModel>>> GetMessageSamples()
        => Ok(await _mediator.Send(new ListMessageSampleQuery()));
}
