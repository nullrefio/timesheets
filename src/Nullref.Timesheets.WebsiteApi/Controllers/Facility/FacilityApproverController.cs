using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Facility;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The accounts that approve a facility's timesheets")]
public class FacilityApproverController : AppControllerBase
{
    public FacilityApproverController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{FacilityController.ControllerMainPath}/{{facilityId:guid}}/approver";

    [HttpGet]
    [HasPermission(PermissionConstants.FacilityView)]
    [SwaggerOperation(Summary = "List a facility's approvers")]
    public async Task<ActionResult<List<FacilityApproverModel>>> GetApprovers([FromRoute, Required] Guid facilityId)
        => Ok(await _mediator.Send(new ListApproversFacilityQuery(facilityId)));

    [HttpPost]
    [HasPermission(PermissionConstants.FacilityManage)]
    [SwaggerOperation(Summary = "Add an approver to a facility; returns the facility's approvers")]
    public async Task<ActionResult<List<FacilityApproverModel>>> CreateApprover([FromRoute, Required] Guid facilityId, [FromBody, Required] AddFacilityApproverModel model)
        => CreatedModel(await _mediator.Send(new AddApproverFacilityCommand(facilityId, model)));

    [HttpDelete($"{{{nameof(appUserId)}:guid}}")]
    [HasPermission(PermissionConstants.FacilityManage)]
    [SwaggerOperation(Summary = "Remove an approver from a facility")]
    public async Task<ActionResult> DeleteApprover([FromRoute, Required] Guid facilityId, [FromRoute, Required] Guid appUserId)
    {
        await _mediator.Send(new RemoveApproverFacilityCommand(facilityId, appUserId));
        return NoContent();
    }
}
