using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.RateCard.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers.Assignment;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Rate cards: pay and bill rates for an assignment over a date range")]
public class AssignmentRateCardController : AppControllerBase
{
    public AssignmentRateCardController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = $"{AssignmentController.ControllerMainPath}/{{assignmentId:guid}}/rate-card";

    [HttpGet]
    [HasPermission(PermissionConstants.AssignmentView)]
    [SwaggerOperation(Summary = "List an assignment's rate cards (rates are hidden from roles that may not see them)")]
    public async Task<ActionResult<List<RateCardModel>>> GetRateCards([FromRoute, Required] Guid assignmentId)
        => Ok(await _mediator.Send(new ListRateCardQuery(assignmentId)));

    [HttpPost]
    [HasPermission(PermissionConstants.RateCardManage)]
    [SwaggerOperation(Summary = "Add a rate card to an assignment")]
    public async Task<ActionResult<RateCardModel>> CreateRateCard([FromRoute, Required] Guid assignmentId, [FromBody, Required] SaveRateCardModel model)
        => CreatedModel(await _mediator.Send(new CreateRateCardCommand(assignmentId, model)));

    [HttpPut($"{{{nameof(rateCardId)}:guid}}")]
    [HasPermission(PermissionConstants.RateCardManage)]
    [SwaggerOperation(Summary = "Update a rate card")]
    public async Task<ActionResult<RateCardModel>> UpdateRateCard([FromRoute, Required] Guid assignmentId, [FromRoute, Required] Guid rateCardId, [FromBody, Required] SaveRateCardModel model)
        => Ok(await _mediator.Send(new UpdateRateCardCommand(assignmentId, rateCardId, model)));

    [HttpDelete($"{{{nameof(rateCardId)}:guid}}")]
    [HasPermission(PermissionConstants.RateCardManage)]
    [SwaggerOperation(Summary = "Delete a rate card")]
    public async Task<ActionResult> DeleteRateCard([FromRoute, Required] Guid assignmentId, [FromRoute, Required] Guid rateCardId)
    {
        await _mediator.Send(new DeleteRateCardCommand(assignmentId, rateCardId));
        return NoContent();
    }
}
