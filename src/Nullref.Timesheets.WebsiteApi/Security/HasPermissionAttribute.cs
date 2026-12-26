using Microsoft.AspNetCore.Mvc.Filters;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;

namespace Nullref.Timesheets.WebsiteApi.Security;

/// <summary>
/// The caller's role must hold at least one of the listed permissions (OR semantics). The role is read from the
/// database on every request (<see cref="IPermissionChecker"/>), not from the token. This is the first gate; the service
/// then applies the same permission and the ownership or facility scope, so removing this attribute never opens data.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class HasPermissionAttribute : TypeFilterAttribute
{
    public HasPermissionAttribute(params PermissionConstants[] permissions)
        : base(typeof(HasPermissionFilter))
    {
        if (permissions is null || permissions.Length == 0)
            throw new ArgumentException("At least one permission is required.", nameof(permissions));

        Permissions = permissions;
        Arguments = [permissions];
    }

    public IReadOnlyCollection<PermissionConstants> Permissions { get; }
}

/// <summary>
/// Marks an action that deliberately has no role gate: sign-in, "who am I" and the private approval link. It is a
/// marker only; the convention test requires that every action carries this or <see cref="HasPermissionAttribute"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class HasPermissionSkipValidateAttribute : Attribute
{
}

public sealed class HasPermissionFilter : IAsyncAuthorizationFilter
{
    private readonly IReadOnlyCollection<PermissionConstants> _permissions;
    private readonly IPermissionChecker _checker;

    public HasPermissionFilter(PermissionConstants[] permissions, IPermissionChecker checker)
    {
        _permissions = permissions;
        _checker = checker;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        // [AllowAnonymous] actions are never gated by role.
        if (context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any())
            return;

        // A thrown ForbiddenException/UnauthorizedException is mapped to 403/401 by ExceptionHandlerMiddleware.
        await _checker.RequireAny(_permissions);
    }
}
