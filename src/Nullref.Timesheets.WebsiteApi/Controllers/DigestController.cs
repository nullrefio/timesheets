using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The Monday digest: a preview, and one sent to the caller now")]
public class DigestController : AppControllerBase
{
    public DigestController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "digest";

    [HttpGet]
    [HasPermission(PermissionConstants.TimesheetView)]
    [SwaggerOperation(Summary = "Preview the weekly digest as the caller's role sees it")]
    public async Task<ActionResult<DigestModel>> GetDigest()
        => Ok(await _mediator.Send(new GetDigestQuery()));

    [HttpPost("send")]
    [HasPermission(PermissionConstants.TimesheetView)]
    [SwaggerOperation(Summary = "Email the caller the weekly digest now, with its PDF")]
    public async Task<ActionResult<DigestModel>> ExecuteSendDigest()
        => Ok(await _mediator.Send(new SendToMeDigestCommand()));
}
