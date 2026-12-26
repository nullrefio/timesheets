using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Services;

public interface IDigestService
{
    /// <summary>What the Monday digest would say if it went now, for the caller's role.</summary>
    [QueryMethod]
    Task<DigestModel> Get();

    /// <summary>Emails the caller the digest now, with its PDF, whether or not they have the weekly digest switched on.</summary>
    [CommandMethod]
    Task<DigestModel> SendToMe();
}

/// <summary>
/// The preview and "send me one now" behind the digest card on the notification settings. Open to staff roles (administrators, Billing, Payroll,
/// account managers, viewers); a clinician or a facility approver has no digest.
/// </summary>
[ScopedLifetime]
public class DigestService : ServiceBase, IDigestService
{
    private readonly IDigestBuilder _builder;
    private readonly IDigestSender _sender;

    public DigestService(IServiceConfiguration serviceConfiguration, IDigestBuilder builder, IDigestSender sender)
        : base(serviceConfiguration)
    {
        _builder = builder.ThrowIfArgumentNull();
        _sender = sender.ThrowIfArgumentNull();
    }

    public async Task<DigestModel> Get()
    {
        var caller = await Staff();
        return await _builder.Build(caller.Role);
    }

    public async Task<DigestModel> SendToMe()
    {
        var caller = await Staff();
        return await _sender.Send(caller, requested: true);
    }

    private async Task<DbEntity.AppUser> Staff()
    {
        var caller = await RequirePermission(PermissionConstants.TimesheetView);
        if (!DigestRoles.Receives(caller.Role))
            throw new ForbiddenException();

        return caller;
    }
}

/// <summary>Who has a digest.</summary>
public static class DigestRoles
{
    public static readonly IReadOnlyList<UserRoleConstants> All =
        [UserRoleConstants.Admin, UserRoleConstants.Billing, UserRoleConstants.Payroll, UserRoleConstants.AccountManager, UserRoleConstants.Viewer];

    public static bool Receives(UserRoleConstants role) => All.Contains(role);
}
