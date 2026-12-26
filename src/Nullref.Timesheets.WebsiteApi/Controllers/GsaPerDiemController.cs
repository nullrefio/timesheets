using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.GsaPerDiem.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Federal lodging and meals maximums (GSA per diem)")]
public class GsaPerDiemController : AppControllerBase
{
    public GsaPerDiemController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "gsa-per-diem";

    [HttpGet]
    [HasPermission(PermissionConstants.RateCardManage)]
    [SwaggerOperation(Summary = "The federal lodging and meals maximums for an assignment's facility in the month of a date")]
    public async Task<ActionResult<GsaLimitModel>> GetGsaLimit([FromQuery, Required] Guid assignmentId, [FromQuery, Required] LocalDate date)
        => Ok(await _mediator.Send(new LimitGsaPerDiemQuery(assignmentId, date)));
}
