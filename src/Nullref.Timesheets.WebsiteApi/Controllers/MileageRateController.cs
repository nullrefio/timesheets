using Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.MileageRate.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Per-mile rates for mileage expenses")]
public class MileageRateController : AppControllerBase
{
    public MileageRateController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "mileage-rate";

    [HttpGet]
    [HasPermission(PermissionConstants.RateCardManage)]
    [SwaggerOperation(Summary = "List the mileage rates: the defaults and any facility or assignment overrides")]
    public async Task<ActionResult<List<MileageRateModel>>> GetMileageRates()
        => Ok(await _mediator.Send(new ListMileageRateQuery()));

    [HttpPost]
    [HasPermission(PermissionConstants.RateCardManage)]
    [SwaggerOperation(Summary = "Add a mileage rate that applies from a date")]
    public async Task<ActionResult<MileageRateModel>> CreateMileageRate([FromBody, Required] SaveMileageRateModel model)
        => CreatedModel(await _mediator.Send(new CreateMileageRateCommand(model)));

    [HttpDelete($"{{{nameof(mileageRateId)}:guid}}")]
    [HasPermission(PermissionConstants.RateCardManage)]
    [SwaggerOperation(Summary = "Delete a mileage rate (saved expenses keep the amounts they were priced at)")]
    public async Task<ActionResult> DeleteMileageRate([FromRoute, Required] Guid mileageRateId)
    {
        await _mediator.Send(new DeleteMileageRateCommand(mileageRateId));
        return NoContent();
    }
}
