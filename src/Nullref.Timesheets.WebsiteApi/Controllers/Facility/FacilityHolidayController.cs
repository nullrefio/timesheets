using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Facility.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Facility;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("A facility's holidays (they raise the pay rate)")]
public class FacilityHolidayController : AppControllerBase
{
    public FacilityHolidayController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{FacilityController.ControllerMainPath}/{{facilityId:guid}}/holiday";

    [HttpGet]
    [HasPermission(PermissionConstants.FacilityView)]
    [SwaggerOperation(Summary = "List a facility's holidays")]
    public async Task<ActionResult<List<HolidayModel>>> GetHolidays([FromRoute, Required] Guid facilityId)
        => Ok(await _mediator.Send(new ListHolidaysFacilityQuery(facilityId)));

    [HttpPost]
    [HasPermission(PermissionConstants.FacilityManage)]
    [SwaggerOperation(Summary = "Add a holiday to a facility")]
    public async Task<ActionResult<HolidayModel>> CreateHoliday([FromRoute, Required] Guid facilityId, [FromBody, Required] SaveHolidayModel model)
        => CreatedModel(await _mediator.Send(new AddHolidayFacilityCommand(facilityId, model)));

    [HttpDelete($"{{{nameof(holidayId)}:guid}}")]
    [HasPermission(PermissionConstants.FacilityManage)]
    [SwaggerOperation(Summary = "Remove a holiday from a facility")]
    public async Task<ActionResult> DeleteHoliday([FromRoute, Required] Guid facilityId, [FromRoute, Required] Guid holidayId)
    {
        await _mediator.Send(new RemoveHolidayFacilityCommand(facilityId, holidayId));
        return NoContent();
    }
}
