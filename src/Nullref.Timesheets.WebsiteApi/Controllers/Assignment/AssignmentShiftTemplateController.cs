using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ShiftTemplate.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Assignment;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Shift patterns on an assignment, used to fill the week grid")]
public class AssignmentShiftTemplateController : AppControllerBase
{
    public AssignmentShiftTemplateController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{AssignmentController.ControllerMainPath}/{{assignmentId:guid}}/shift-template";

    [HttpGet]
    [HasPermission(PermissionConstants.AssignmentView)]
    [SwaggerOperation(Summary = "List the shift patterns on an assignment")]
    public async Task<ActionResult<List<ShiftTemplateModel>>> GetShiftTemplates([FromRoute, Required] Guid assignmentId)
        => Ok(await _mediator.Send(new ListShiftTemplateQuery(assignmentId)));

    [HttpPost]
    [HasPermission(PermissionConstants.AssignmentManage, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Add a shift pattern (the clinician or agency staff)")]
    public async Task<ActionResult<ShiftTemplateModel>> CreateShiftTemplate([FromRoute, Required] Guid assignmentId, [FromBody, Required] SaveShiftTemplateModel model)
        => CreatedModel(await _mediator.Send(new CreateShiftTemplateCommand(assignmentId, model)));

    [HttpPut($"{{{nameof(shiftTemplateId)}:guid}}")]
    [HasPermission(PermissionConstants.AssignmentManage, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Change a shift pattern")]
    public async Task<ActionResult<ShiftTemplateModel>> UpdateShiftTemplate([FromRoute, Required] Guid assignmentId, [FromRoute, Required] Guid shiftTemplateId, [FromBody, Required] SaveShiftTemplateModel model)
        => Ok(await _mediator.Send(new UpdateShiftTemplateCommand(assignmentId, shiftTemplateId, model)));

    [HttpDelete($"{{{nameof(shiftTemplateId)}:guid}}")]
    [HasPermission(PermissionConstants.AssignmentManage, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Delete a shift pattern")]
    public async Task<ActionResult> DeleteShiftTemplate([FromRoute, Required] Guid assignmentId, [FromRoute, Required] Guid shiftTemplateId)
    {
        await _mediator.Send(new DeleteShiftTemplateCommand(assignmentId, shiftTemplateId));
        return NoContent();
    }
}
