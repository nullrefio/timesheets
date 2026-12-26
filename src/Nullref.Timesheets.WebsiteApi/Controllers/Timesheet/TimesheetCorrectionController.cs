using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Correction.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Correction.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftEntry.Models;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Corrections to approved or invoiced time")]
public class TimesheetCorrectionController : AppControllerBase
{
    public TimesheetCorrectionController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{TimesheetController.ControllerMainPath}/{{timesheetId:guid}}/correction";
    internal const string VoidPath = "void";
    internal const string ApprovePath = "approve";
    internal const string RejectPath = "reject";

    [HttpPost]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Request a correction: replace a shift entry, or add missed time")]
    public async Task<ActionResult<ShiftEntryModel>> CreateCorrection([FromRoute, Required] Guid timesheetId, [FromBody, Required] RequestCorrectionModel model)
        => CreatedModel(await _mediator.Send(new RequestCorrectionCommand(timesheetId, model)));

    [HttpPost(VoidPath)]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Request that an approved shift entry be removed")]
    public async Task<ActionResult<ShiftEntryModel>> CreateVoid([FromRoute, Required] Guid timesheetId, [FromBody, Required] RequestVoidModel model)
        => CreatedModel(await _mediator.Send(new RequestVoidCorrectionCommand(timesheetId, model)));

    [HttpDelete($"{{{nameof(shiftEntryId)}:guid}}")]
    [HasPermission(PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Withdraw a pending correction")]
    public async Task<ActionResult> DeleteCorrection([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid shiftEntryId)
    {
        await _mediator.Send(new WithdrawCorrectionCommand(timesheetId, shiftEntryId));
        return NoContent();
    }

    [HttpPost($"{{{nameof(shiftEntryId)}:guid}}/{ApprovePath}")]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Approve a pending correction")]
    public async Task<ActionResult> ExecuteApprove([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid shiftEntryId)
    {
        await _mediator.Send(new ApproveCorrectionCommand(timesheetId, shiftEntryId));
        return Ok();
    }

    [HttpPost($"{{{nameof(shiftEntryId)}:guid}}/{RejectPath}")]
    [HasPermission(PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "Reject a pending correction, with a reason")]
    public async Task<ActionResult> ExecuteReject([FromRoute, Required] Guid timesheetId, [FromRoute, Required] Guid shiftEntryId, [FromBody, Required] RejectModel model)
    {
        await _mediator.Send(new RejectCorrectionCommand(timesheetId, shiftEntryId, model));
        return Ok();
    }
}
