using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Approving several submitted timesheets at once")]
public class ApprovalBulkController : AppControllerBase
{
    public ApprovalBulkController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "approval";

    [HttpPost("approve-many")]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Approve the listed timesheets; each is signed and recorded on its own and one that cannot be approved is reported, not fatal")]
    public async Task<ActionResult<ApproveManyResultModel>> ExecuteApproveMany([FromBody, Required] ApproveManyModel model)
        => Ok(await _mediator.Send(new ApproveManyApprovalCommand(model)));
}
