using Nullref.Timesheets.DataStorage.Services.Core.Features.Earnings.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Earnings.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The signed-in clinician's own gross earnings and next pay date")]
public class EarningsController : AppControllerBase
{
    public EarningsController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "earnings";

    [HttpGet]
    [HasPermission(PermissionConstants.PayRateView)]
    [SwaggerOperation(Summary = "The caller's gross pay: this week, last pay, year to date and a row per week")]
    public async Task<ActionResult<EarningsModel>> GetEarnings()
        => Ok(await _mediator.Send(new GetEarningsQuery()));
}
