using Microsoft.AspNetCore.RateLimiting;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Commands;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Queries;
using Nullref.Timesheets.WebsiteApi.Startup;

namespace Nullref.Timesheets.WebsiteApi.Controllers;

[Route($"api/v{{version:apiVersion}}/{ControllerMainPath}")]
[SwaggerTag("Sign-in and the signed-in account")]
public class AuthController : AppControllerBase
{
    public AuthController(ILoggerFactory loggerFactory, IMediator mediator)
        : base(loggerFactory, mediator)
    {
    }

    internal const string ControllerMainPath = "auth";
    internal const string LoginPath = "login";
    internal const string MePath = "me";
    internal const string PasswordPath = "password";
    internal const string ProfilePath = "profile";
    internal const string PasswordResetPath = "password-reset";
    internal const string InvitePath = "invite";
    internal const string SignInLinkPath = "sign-in-link";

    [HttpPost(LoginPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.LoginPolicy)]
    [SwaggerOperation(Summary = "Sign in with email and password")]
    public async Task<ActionResult<TokenResultModel>> ExecuteLogin([FromBody, Required] LoginModel model)
        => Ok(await _mediator.Send(new LoginAuthCommand(model)));

    [HttpGet(MePath)]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Get the signed-in account, its permissions and its scope")]
    public async Task<ActionResult<CurrentUserModel>> GetMe()
        => Ok(await _mediator.Send(new GetCurrentAuthQuery()));

    [HttpPut(PasswordPath)]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Change the signed-in account's password; every other session ends and a new token is returned")]
    public async Task<ActionResult<TokenResultModel>> UpdatePassword([FromBody, Required] ChangePasswordModel model)
        => Ok(await _mediator.Send(new ChangePasswordAuthCommand(model)));

    [HttpPut(ProfilePath)]
    [HasPermissionSkipValidate]
    [SwaggerOperation(Summary = "Change the signed-in account's own name")]
    public async Task<ActionResult<CurrentUserModel>> UpdateProfile([FromBody, Required] UpdateProfileModel model)
        => Ok(await _mediator.Send(new UpdateProfileAuthCommand(model)));

    [HttpPost(PasswordResetPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.RecoveryPolicy)]
    [SwaggerOperation(Summary = "Ask for a password-reset link by email or text (always 202; it never says whether the address has an account)")]
    public async Task<ActionResult> ExecuteRequestPasswordResetNoReturn([FromBody, Required] RequestPasswordResetModel model)
    {
        await _mediator.Send(new RequestPasswordResetAccountCommand(model));
        return Accepted();
    }

    [HttpGet($"{PasswordResetPath}/{{token}}")]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.RecoveryPolicy)]
    [SwaggerOperation(Summary = "Who a password-reset link is for")]
    public async Task<ActionResult<AccountTokenInfoModel>> GetPasswordReset([FromRoute, Required, StringLength(200)] string token)
        => Ok(await _mediator.Send(new FindAccountQuery(token, UserTokenPurposeConstants.PasswordReset)));

    [HttpPost($"{PasswordResetPath}/{{token}}")]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.RecoveryPolicy)]
    [SwaggerOperation(Summary = "Choose a new password with a reset link (single use); every session ends and the caller is signed in")]
    public async Task<ActionResult<TokenResultModel>> ExecuteResetPassword([FromRoute, Required, StringLength(200)] string token, [FromBody, Required] ResetPasswordModel model)
        => Ok(await _mediator.Send(new ResetPasswordAccountCommand(token, model)));

    [HttpGet($"{InvitePath}/{{token}}")]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.RecoveryPolicy)]
    [SwaggerOperation(Summary = "Who an invitation is for")]
    public async Task<ActionResult<AccountTokenInfoModel>> GetInvite([FromRoute, Required, StringLength(200)] string token)
        => Ok(await _mediator.Send(new FindAccountQuery(token, UserTokenPurposeConstants.Invite)));

    [HttpPost($"{InvitePath}/{{token}}")]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.RecoveryPolicy)]
    [SwaggerOperation(Summary = "Accept an invitation by choosing a password (single use); the caller is signed in")]
    public async Task<ActionResult<TokenResultModel>> ExecuteAcceptInvite([FromRoute, Required, StringLength(200)] string token, [FromBody, Required] AcceptInviteModel model)
        => Ok(await _mediator.Send(new AcceptInviteAccountCommand(token, model)));

    [HttpPost(SignInLinkPath)]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.RecoveryPolicy)]
    [SwaggerOperation(Summary = "Ask for a one-time sign-in link (clinicians and approvers; always 202)")]
    public async Task<ActionResult> ExecuteRequestSignInLinkNoReturn([FromBody, Required] RequestSignInLinkModel model)
    {
        await _mediator.Send(new RequestSignInLinkAccountCommand(model));
        return Accepted();
    }

    [HttpPost($"{SignInLinkPath}/{{token}}")]
    [AllowAnonymous]
    [HasPermissionSkipValidate]
    [EnableRateLimiting(RateLimitSettings.RecoveryPolicy)]
    [SwaggerOperation(Summary = "Sign in with a one-time sign-in link (single use)")]
    public async Task<ActionResult<TokenResultModel>> ExecuteRedeemSignInLink([FromRoute, Required, StringLength(200)] string token)
        => Ok(await _mediator.Send(new RedeemSignInLinkAccountCommand(token)));
}
