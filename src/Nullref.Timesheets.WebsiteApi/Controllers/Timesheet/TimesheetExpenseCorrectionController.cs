using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Expense.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseCorrection.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseCorrection.Models;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Corrections to approved or invoiced expenses")]
public class TimesheetExpenseCorrectionController : AppControllerBase
{
    public TimesheetExpenseCorrectionController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{TimesheetController.ControllerMainPath}/{{timesheetId:guid}}/expense-correction";
    internal const string VoidPath = "void";
    internal const string ApprovePath = "approve";
    internal const string RejectPath = "reject";

    [HttpPost($"{{{nameof(expenseId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Request a correction to an approved expense")]
    public async Task<ActionResult<ExpenseModel>> CreateExpenseCorrection([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid expenseId, [FromBody, Required] RequestExpenseCorrectionModel model)
        => CreatedModel(await _mediator.Send(new RequestExpenseCorrectionCommand(timesheetId, expenseId, model)));

    [HttpPost($"{{{nameof(expenseId)}:guid}}/{VoidPath}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Request that an approved expense be removed")]
    public async Task<ActionResult<ExpenseModel>> CreateExpenseVoid([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid expenseId, [FromBody, Required] RequestExpenseVoidModel model)
        => CreatedModel(await _mediator.Send(new RequestVoidExpenseCorrectionCommand(timesheetId, expenseId, model)));

    [HttpDelete($"{{{nameof(correctionId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Withdraw a pending expense correction")]
    public async Task<ActionResult> DeleteExpenseCorrection([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid correctionId)
    {
        await _mediator.Send(new WithdrawExpenseCorrectionCommand(timesheetId, correctionId));
        return NoContent();
    }

    [HttpPost($"{{{nameof(correctionId)}:guid}}/{ApprovePath}")]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Approve a pending expense correction")]
    public async Task<ActionResult> ExecuteApprove([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid correctionId)
    {
        await _mediator.Send(new ApproveExpenseCorrectionCommand(timesheetId, correctionId));
        return Ok();
    }

    [HttpPost($"{{{nameof(correctionId)}:guid}}/{RejectPath}")]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Reject a pending expense correction, with a reason")]
    public async Task<ActionResult> ExecuteReject([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid correctionId, [FromBody, Required] RejectModel model)
    {
        await _mediator.Send(new RejectExpenseCorrectionCommand(timesheetId, correctionId, model));
        return Ok();
    }
}
