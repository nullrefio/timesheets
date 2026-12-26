using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Attestation.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Timesheet;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Who signed a timesheet")]
public class TimesheetAttestationController : AppControllerBase
{
    public TimesheetAttestationController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{TimesheetController.ControllerMainPath}/{{timesheetId:guid}}/attestation";

    [HttpGet]
    [HasPermission(PermissionConstants.TimesheetView, PermissionConstants.TimesheetRecord, PermissionConstants.TimesheetApprove)]
    [SwaggerOperation(Summary = "List the signatures on a timesheet: the clinician's certification and the approver's sign-off")]
    public async Task<ActionResult<List<AttestationModel>>> GetAttestations([FromRoute, Required] Guid timesheetId)
        => Ok(await _mediator.Send(new ListAttestationQuery(timesheetId)));
}
