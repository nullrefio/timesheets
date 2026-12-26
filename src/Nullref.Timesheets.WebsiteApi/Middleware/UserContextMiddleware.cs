using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Nullref.Timesheets.DataStorage;
using Nullref.Timesheets.DataStorage.Services.Core;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;

namespace Nullref.Timesheets.WebsiteApi.Middleware;

/// <summary>
/// Copies the validated bearer token's account id onto the request's <see cref="UserContextModel"/>, once, so no
/// controller or service ever takes the caller as an argument. Must run after <c>UseAuthentication</c> and before
/// <c>UseAuthorization</c>. An anonymous request leaves the id at <see cref="Guid.Empty"/>, which matches no account.
/// </summary>
/// <remarks>
/// A signed-in request is also checked against the account's security stamp: a token issued before a password change, a reset, a
/// deactivation or a role change carries the old stamp and gets a 401 here, which signs the browser out.
/// </remarks>
public class UserContextMiddleware
{
    private readonly RequestDelegate _next;

    public UserContextMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task Invoke(HttpContext context, UserContextModel userContext, DataContext data)
    {
        var id = context.User.FindFirstValue(ClaimTypes.NameIdentifier) ?? context.User.FindFirstValue("sub");
        if (Guid.TryParse(id, out var userId))
        {
            var stamp = context.User.FindFirstValue(TokenService.StampClaim);
            var current = await data.AppUser.AsNoTracking().Where(x => x.Id == userId).Select(x => x.SecurityStamp).FirstOrDefaultAsync();
            if (current is null || !string.Equals(current, stamp, StringComparison.Ordinal))
            {
                context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            userContext.UserId = userId;
        }

        userContext.IpAddress = context.Connection.RemoteIpAddress?.ToString() ?? string.Empty;
        userContext.UserAgent = context.Request.Headers.UserAgent.ToString();
        userContext.TrackingId = Guid.TryParse(context.TraceIdentifier, out var tracking) ? tracking : Guid.NewGuid();

        await _next(context);
    }
}
