using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityBilling.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Facility;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Who a facility's invoices are emailed to")]
public class FacilityBillingController : AppControllerBase
{
    public FacilityBillingController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{FacilityController.ControllerMainPath}/{{facilityId:guid}}/billing";

    [HttpGet]
    [HasPermission(PermissionConstants.InvoiceView)]
    [SwaggerOperation(Summary = "Get a facility's billing contacts and reminder setting")]
    public async Task<ActionResult<FacilityBillingModel>> GetBilling([FromRoute, Required] Guid facilityId)
        => Ok(await _mediator.Send(new FindFacilityBillingQuery(facilityId)));

    [HttpPut]
    [HasPermission(PermissionConstants.InvoiceManage)]
    [SwaggerOperation(Summary = "Save a facility's billing contacts and reminder setting")]
    public async Task<ActionResult<FacilityBillingModel>> UpdateBilling([FromRoute, Required] Guid facilityId, [FromBody, Required] SaveFacilityBillingModel model)
        => Ok(await _mediator.Send(new UpdateFacilityBillingCommand(facilityId, model)));
}
