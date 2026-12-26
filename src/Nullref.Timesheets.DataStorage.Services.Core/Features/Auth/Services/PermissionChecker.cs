using Nullref.Common.ModelBases.Exceptions;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Auth.Services;

/// <summary>
/// Answers "may the caller do this kind of thing?" for the API's <c>[HasPermission]</c> filter. An internal seam,
/// not an API operation (no CQRS attribute): the controller-level check is the first gate, and each service still
/// applies its own check and its ownership or facility scope.
/// </summary>
public interface IPermissionChecker
{
    Task RequireAny(IReadOnlyCollection<PermissionConstants> permissions);
}

[ScopedLifetime]
public class PermissionChecker : ServiceBase, IPermissionChecker
{
    public PermissionChecker(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    /// <summary>Passes when the caller's role holds at least one of <paramref name="permissions"/> (OR semantics).</summary>
    /// <exception cref="UnauthorizedException">No active signed-in account.</exception>
    /// <exception cref="ForbiddenException">The account's role holds none of them.</exception>
    public async Task RequireAny(IReadOnlyCollection<PermissionConstants> permissions)
    {
        var caller = await GetCaller();

        if (!permissions.Any(x => RolePermissions.Has(caller.Role, x)))
            throw new ForbiddenException();
    }
}
