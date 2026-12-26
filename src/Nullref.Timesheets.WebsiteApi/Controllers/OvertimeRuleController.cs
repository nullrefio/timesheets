using Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.OvertimeRule.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("The overtime presets, with their thresholds and worked examples")]
public class OvertimeRuleController : AppControllerBase
{
    public OvertimeRuleController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "overtime-rule";

    [HttpGet]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "List the overtime presets with their thresholds and a worked example each (public: the Pay rules page shows it)")]
    public async Task<ActionResult<List<OvertimeRuleModel>>> GetOvertimeRules()
        => Ok(await _mediator.Send(new ListOvertimeRuleQuery()));

    [HttpGet("default")]
    [HasPermission(PermissionConstants.AssignmentManage)]
    [SwaggerOperation(Summary = "The overtime preset a facility in a state starts with, and why")]
    public async Task<ActionResult<OvertimeDefaultModel>> GetOvertimeDefault([FromQuery] string? state)
        => Ok(await _mediator.Send(new DefaultOvertimeRuleQuery(state)));
}
