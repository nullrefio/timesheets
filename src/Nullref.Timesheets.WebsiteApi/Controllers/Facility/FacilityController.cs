using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Facility;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Facilities")]
public class FacilityController : AppControllerBase
{
    public FacilityController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "facility";

    [HttpGet]
    [HasPermission(PermissionConstants.FacilityView, PermissionConstants.TimesheetApprove, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "List the facilities the caller may see")]
    public async Task<ActionResult<List<FacilityModel>>> GetFacilities()
        => Ok(await _mediator.Send(new ListFacilityQuery()));

    [HttpGet($"{{{nameof(facilityId)}:guid}}")]
    [HasPermission(PermissionConstants.FacilityView, PermissionConstants.TimesheetApprove, PermissionConstants.TimesheetRecord)]
    [SwaggerOperation(Summary = "Get a facility")]
    public async Task<ActionResult<FacilityModel>> GetFacility([FromRoute, Required] Guid facilityId)
        => Ok(await _mediator.Send(new FindFacilityQuery(facilityId)));

    [HttpPost]
    [HasPermission(PermissionConstants.FacilityManage)]
    [SwaggerOperation(Summary = "Create a facility")]
    public async Task<ActionResult<FacilityModel>> CreateFacility([FromBody, Required] SaveFacilityModel model)
        => CreatedModel(await _mediator.Send(new CreateFacilityCommand(model)));

    [HttpPut($"{{{nameof(facilityId)}:guid}}")]
    [HasPermission(PermissionConstants.FacilityManage)]
    [SwaggerOperation(Summary = "Update a facility")]
    public async Task<ActionResult<FacilityModel>> UpdateFacility([FromRoute, Required] Guid facilityId, [FromBody, Required] SaveFacilityModel model)
        => Ok(await _mediator.Send(new UpdateFacilityCommand(facilityId, model)));
}
