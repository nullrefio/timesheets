using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Assignment.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Assignment;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Assignments: a clinician placed at a facility")]
public class AssignmentController : AppControllerBase
{
    public AssignmentController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "assignment";

    [HttpGet]
    [HasPermission(PermissionConstants.AssignmentView)]
    [SwaggerOperation(Summary = "List the assignments the caller may see")]
    public async Task<ActionResult<PaginatedResponseModel<AssignmentModel>>> GetAssignments([FromQuery, Required] AssignmentFilterModel filter)
        => Ok(await _mediator.Send(new ListAssignmentQuery(filter)));

    [HttpGet($"{{{nameof(assignmentId)}:guid}}")]
    [HasPermission(PermissionConstants.AssignmentView)]
    [SwaggerOperation(Summary = "Get an assignment")]
    public async Task<ActionResult<AssignmentModel>> GetAssignment([FromRoute, Required] Guid assignmentId)
        => Ok(await _mediator.Send(new FindAssignmentQuery(assignmentId)));

    [HttpGet($"{{{nameof(assignmentId)}:guid}}/overtime-history")]
    [HasPermission(PermissionConstants.AssignmentView)]
    [SwaggerOperation(Summary = "Every time the assignment's overtime rule was set or changed, newest first, with who and why")]
    public async Task<ActionResult<List<AssignmentRuleChangeModel>>> GetOvertimeHistory([FromRoute, Required] Guid assignmentId)
        => Ok(await _mediator.Send(new OvertimeHistoryAssignmentQuery(assignmentId)));

    [HttpGet("account-managers")]
    [HasPermission(PermissionConstants.AssignmentView)]
    [SwaggerOperation(Summary = "The active staff an assignment can be given to as account manager")]
    public async Task<ActionResult<List<AssignmentAccountManagerModel>>> GetAccountManagers()
        => Ok(await _mediator.Send(new AccountManagersAssignmentQuery()));

    [HttpPost]
    [HasPermission(PermissionConstants.AssignmentManage)]
    [SwaggerOperation(Summary = "Create an assignment")]
    public async Task<ActionResult<AssignmentModel>> CreateAssignment([FromBody, Required] SaveAssignmentModel model)
        => CreatedModel(await _mediator.Send(new CreateAssignmentCommand(model)));

    [HttpPut($"{{{nameof(assignmentId)}:guid}}")]
    [HasPermission(PermissionConstants.AssignmentManage)]
    [SwaggerOperation(Summary = "Update an assignment")]
    public async Task<ActionResult<AssignmentModel>> UpdateAssignment([FromRoute, Required] Guid assignmentId, [FromBody, Required] SaveAssignmentModel model)
        => Ok(await _mediator.Send(new UpdateAssignmentCommand(assignmentId, model)));
}
