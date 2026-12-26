using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseRule.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseRule.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.ExpenseRule.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Facility;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("A facility's expense markup and per-type limits")]
public class FacilityExpenseRuleController : AppControllerBase
{
    public FacilityExpenseRuleController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{FacilityController.ControllerMainPath}/{{facilityId:guid}}/expense-rule";

    [HttpGet]
    [HasPermission(PermissionConstants.FacilityManage)]
    [SwaggerOperation(Summary = "Get a facility's expense rules")]
    public async Task<ActionResult<ExpenseRulesModel>> GetExpenseRules([FromRoute, Required] Guid facilityId)
        => Ok(await _mediator.Send(new GetExpenseRuleQuery(facilityId)));

    [HttpPut]
    [HasPermission(PermissionConstants.FacilityManage)]
    [SwaggerOperation(Summary = "Replace a facility's expense rules")]
    public async Task<ActionResult<ExpenseRulesModel>> UpdateExpenseRules([FromRoute, Required] Guid facilityId, [FromBody, Required] SaveExpenseRulesModel model)
        => Ok(await _mediator.Send(new SaveExpenseRuleCommand(facilityId, model)));
}
