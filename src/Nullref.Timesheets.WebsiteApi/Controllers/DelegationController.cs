using Nullref.Timesheets.DataStorage.Services.Core.Features.Delegation.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Delegation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Delegation.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Out of office: an approver hands their timesheets to another approver for a few days")]
public class DelegationController : AppControllerBase
{
    public DelegationController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "delegation";

    [HttpGet]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "List my hand-overs, and those made to me, that have not ended")]
    public async Task<ActionResult<List<DelegationModel>>> GetDelegations()
        => Ok(await _mediator.Send(new ListDelegationQuery()));

    [HttpGet("candidate")]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "List the approvers I could hand over to")]
    public async Task<ActionResult<List<DelegateCandidateModel>>> GetDelegateCandidates()
        => Ok(await _mediator.Send(new ListCandidatesDelegationQuery()));

    [HttpPost]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Hand my timesheets to another approver for a range of dates")]
    public async Task<ActionResult<DelegationModel>> CreateDelegation([FromBody, Required] CreateDelegationModel model)
        => CreatedModel(await _mediator.Send(new CreateDelegationCommand(model)));

    [HttpDelete($"{{{nameof(delegationId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "End a hand-over")]
    public async Task<ActionResult> DeleteDelegation([FromRoute, Required] Guid delegationId)
    {
        await _mediator.Send(new DeleteDelegationCommand(delegationId));
        return NoContent();
    }
}
