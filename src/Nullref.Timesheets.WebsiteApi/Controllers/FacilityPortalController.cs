using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityPortal.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.FacilityPortal.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The facility portal home: spend, invoices, clinicians on assignment and approvals")]
public class FacilityPortalController : AppControllerBase
{
    public FacilityPortalController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "facility-portal";

    [HttpGet]
    [HasPermission(PermissionConstants.FacilityPortalView)]
    [SwaggerOperation(Summary = "The facility portal for the caller's facilities (or one of them): bill spend by week and unit, open and paid invoices, clinicians with credential standing, approvals waiting")]
    public async Task<ActionResult<FacilityPortalModel>> GetFacilityPortal([FromQuery, Required] FacilityPortalQueryModel query)
        => Ok(await _mediator.Send(new GetFacilityPortalQuery(query)));

    [HttpGet("weeks")]
    [HasPermission(PermissionConstants.FacilityPortalView)]
    [SwaggerOperation(Summary = "Page through what was billed in each of the last 12 weeks")]
    public async Task<ActionResult<PaginatedResponseModel<PortalWeekSpendModel>>> GetWeeks([FromQuery, Required] FacilityPortalListQueryModel query)
        => Ok(await _mediator.Send(new ListWeeksFacilityPortalQuery(query)));

    [HttpGet("units")]
    [HasPermission(PermissionConstants.FacilityPortalView)]
    [SwaggerOperation(Summary = "Page through the last 12 weeks of billing by unit, largest first")]
    public async Task<ActionResult<PaginatedResponseModel<PortalUnitSpendModel>>> GetUnits([FromQuery, Required] FacilityPortalListQueryModel query)
        => Ok(await _mediator.Send(new ListUnitsFacilityPortalQuery(query)));

    [HttpGet("open-invoices")]
    [HasPermission(PermissionConstants.FacilityPortalView)]
    [SwaggerOperation(Summary = "Page through the issued invoices with something still owed, oldest due date first")]
    public async Task<ActionResult<PaginatedResponseModel<PortalInvoiceModel>>> GetOpenInvoices([FromQuery, Required] FacilityPortalListQueryModel query)
        => Ok(await _mediator.Send(new ListOpenInvoicesFacilityPortalQuery(query)));

    [HttpGet("paid-invoices")]
    [HasPermission(PermissionConstants.FacilityPortalView)]
    [SwaggerOperation(Summary = "Page through the paid invoices, the most recently paid first")]
    public async Task<ActionResult<PaginatedResponseModel<PortalInvoiceModel>>> GetPaidInvoices([FromQuery, Required] FacilityPortalListQueryModel query)
        => Ok(await _mediator.Send(new ListPaidInvoicesFacilityPortalQuery(query)));

    [HttpGet("clinicians")]
    [HasPermission(PermissionConstants.FacilityPortalView)]
    [SwaggerOperation(Summary = "Page through the clinicians with an active assignment today, with their credential standing")]
    public async Task<ActionResult<PaginatedResponseModel<PortalClinicianModel>>> GetClinicians([FromQuery, Required] FacilityPortalListQueryModel query)
        => Ok(await _mediator.Send(new ListCliniciansFacilityPortalQuery(query)));
}
