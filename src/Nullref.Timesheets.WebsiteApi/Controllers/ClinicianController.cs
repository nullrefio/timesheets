using Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Clinician.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Clinicians")]
public class ClinicianController : AppControllerBase
{
    public ClinicianController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "clinician";

    [HttpGet]
    [HasPermission(PermissionConstants.ClinicianView)]
    [SwaggerOperation(Summary = "List clinicians")]
    public async Task<ActionResult<List<ClinicianModel>>> GetClinicians()
        => Ok(await _mediator.Send(new ListClinicianQuery()));

    [HttpGet($"{{{nameof(clinicianId)}:guid}}")]
    [HasPermission(PermissionConstants.ClinicianView)]
    [SwaggerOperation(Summary = "Get a clinician")]
    public async Task<ActionResult<ClinicianModel>> GetClinician([FromRoute, Required] Guid clinicianId)
        => Ok(await _mediator.Send(new FindClinicianQuery(clinicianId)));

    [HttpPost]
    [HasPermission(PermissionConstants.ClinicianManage)]
    [SwaggerOperation(Summary = "Create a clinician")]
    public async Task<ActionResult<ClinicianModel>> CreateClinician([FromBody, Required] SaveClinicianModel model)
        => CreatedModel(await _mediator.Send(new CreateClinicianCommand(model)));

    [HttpPut($"{{{nameof(clinicianId)}:guid}}")]
    [HasPermission(PermissionConstants.ClinicianManage)]
    [SwaggerOperation(Summary = "Update a clinician")]
    public async Task<ActionResult<ClinicianModel>> UpdateClinician([FromRoute, Required] Guid clinicianId, [FromBody, Required] SaveClinicianModel model)
        => Ok(await _mediator.Send(new UpdateClinicianCommand(clinicianId, model)));
}
