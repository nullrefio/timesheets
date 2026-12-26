using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.User.Queries;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Staff, clinician and approver accounts")]
public class UserController : AppControllerBase
{
    public UserController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "user";

    [HttpGet]
    [HasPermission(PermissionConstants.UserView)]
    [SwaggerOperation(Summary = "Page through the accounts")]
    public async Task<ActionResult<PaginatedResponseModel<UserModel>>> GetUsers([FromQuery, Required] UserQueryModel query)
        => Ok(await _mediator.Send(new ListUserQuery(query)));

    [HttpPost]
    [HasPermission(PermissionConstants.UserManage)]
    [SwaggerOperation(Summary = "Create an account and invite the person to choose a password (or give a password to set one)")]
    public async Task<ActionResult<UserModel>> CreateUser([FromBody, Required] CreateUserModel model)
        => CreatedModel(await _mediator.Send(new CreateUserCommand(model)));

    [HttpPost($"{{{nameof(userId)}:guid}}/invite")]
    [HasPermission(PermissionConstants.UserManage)]
    [SwaggerOperation(Summary = "Send the account a fresh invitation (older ones stop working)")]
    public async Task<ActionResult<UserModel>> ExecuteResendInvite([FromRoute, Required] Guid userId)
        => Ok(await _mediator.Send(new ResendInviteUserCommand(userId)));

    [HttpDelete($"{{{nameof(userId)}:guid}}/invite")]
    [HasPermission(PermissionConstants.UserManage)]
    [SwaggerOperation(Summary = "Withdraw an invitation: the unused links stop working and the account is deactivated")]
    public async Task<ActionResult<UserModel>> DeleteInvite([FromRoute, Required] Guid userId)
        => Ok(await _mediator.Send(new RevokeInviteUserCommand(userId)));

    [HttpPost($"{{{nameof(userId)}:guid}}/password-reset")]
    [HasPermission(PermissionConstants.UserManage)]
    [SwaggerOperation(Summary = "Send the account a password-reset link")]
    public async Task<ActionResult<UserModel>> ExecuteSendPasswordReset([FromRoute, Required] Guid userId)
        => Ok(await _mediator.Send(new SendPasswordResetUserCommand(userId)));

    [HttpPost($"{{{nameof(userId)}:guid}}/unlock")]
    [HasPermission(PermissionConstants.UserManage)]
    [SwaggerOperation(Summary = "Unlock an account that was locked by failed sign-ins")]
    public async Task<ActionResult<UserModel>> ExecuteUnlock([FromRoute, Required] Guid userId)
        => Ok(await _mediator.Send(new UnlockUserCommand(userId)));

    [HttpPut($"{{{nameof(userId)}:guid}}")]
    [HasPermission(PermissionConstants.UserManage)]
    [SwaggerOperation(Summary = "Update an account (name, role, active, or a new password)")]
    public async Task<ActionResult<UserModel>> UpdateUser([FromRoute, Required] Guid userId, [FromBody, Required] UpdateUserModel model)
        => Ok(await _mediator.Send(new UpdateUserCommand(userId, model)));
}
