using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Audit.Utilities;
using Nullref.Common.ModelBases.Exceptions;

namespace Nullref.Timesheets.DataStorage.Services.Core;

public interface IServiceConfiguration
{
    DataContext Context { get; }
    ILoggerFactory LoggerFactory { get; }
    IUserContextService UserContextService { get; }
    ICacheProvider LocalCache { get; }
    IDateService DateService { get; }
}

[ScopedLifetime]
public class ServiceConfiguration : IServiceConfiguration
{
    public ServiceConfiguration(
        DataContext context,
        ILoggerFactory loggerFactory,
        IUserContextService userContextService,
        ICacheProvider localCache,
        IDateService dateService)
    {
        Context = context;
        LoggerFactory = loggerFactory;
        UserContextService = userContextService;
        LocalCache = localCache;
        DateService = dateService;
    }

    public DataContext Context { get; }
    public ILoggerFactory LoggerFactory { get; }
    public IUserContextService UserContextService { get; }
    public ICacheProvider LocalCache { get; }
    public IDateService DateService { get; }
}

/// <summary>
/// The base every feature service derives from.
/// </summary>
/// <remarks>
/// The calling account is <c>_userContextService.UserId</c>, an <c>AppUser.Id</c>. The API's
/// <c>UserContextMiddleware</c> puts it there once per request from the validated bearer token, which
/// is why a service can trust it without the controller passing anything. Never take the caller as a
/// method argument (standards.md): a caller id that travels as a parameter is a caller id a future
/// call site can get wrong. An anonymous request leaves it at <see cref="Guid.Empty"/>, which matches
/// no account row.
/// </remarks>
public abstract class ServiceBase : DatabaseService
{
    protected readonly IServiceConfiguration _serviceConfiguration;
    protected ICacheProvider _localCache => _serviceConfiguration.LocalCache;

    /// <summary>The clock. Services read the time from here, never from <c>DateTime.UtcNow</c>, so a test can pin it.</summary>
    protected IDateService _dateService => _serviceConfiguration.DateService;

    protected ServiceBase(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration.Context, serviceConfiguration.LoggerFactory, serviceConfiguration.UserContextService)
    {
        _serviceConfiguration = serviceConfiguration.ThrowIfArgumentNull();
    }

    /// <summary>
    /// Adds an audit-trail entry for a change the caller is making. It is not saved here: the caller's own <c>SaveChangesAsync</c> writes it with
    /// the change, so an entry never exists for a change that failed.
    /// </summary>
    protected void RecordAudit(
        DbEntity.AppUser? actor, AuditEntityKindConstants kind, Guid entityId, AuditActionConstants action, string summary,
        IReadOnlyCollection<AuditChange>? changes = null, Guid? assignmentId = null)
        => AuditRecorder.Add(_context, _userContextService, _dateService.CurrentDate, actor, kind, entityId, action, summary, changes, assignmentId);

    /// <summary>The facilities the caller approves for today: active links, and facilities handed over to them by an approver who is out of office. Empty for anyone else.</summary>
    protected async Task<List<Guid>> GetCallerFacilityIds()
        => await ApproverScope.FacilitiesFor(_context, _userContextService.UserId, DateOnly.FromDateTime(_dateService.CurrentDate));

    /// <summary>
    /// The assignments the caller may see (no tracking): agency staff with <c>AssignmentView</c> see all, a
    /// clinician sees their own, an approver sees those at their facilities. Everyone else is a 403.
    /// Every feature that hangs off an assignment (rate cards, timesheets, invoices) starts here, so the
    /// scope rule lives in one place.
    /// </summary>
    protected async Task<IQueryable<DbEntity.Assignment>> VisibleAssignments()
    {
        var caller = await RequirePermission(PermissionConstants.AssignmentView);
        var query = _context.Assignment.AsNoTracking();

        if (RolePermissions.IsStaff(caller.Role))
            return query;

        if (caller.Role == UserRoleConstants.Clinician)
        {
            var clinicianId = await GetCallerClinicianId();
            return query.Where(x => x.ClinicianId == clinicianId);
        }

        var facilityIds = await GetCallerFacilityIds();
        return query.Where(x => facilityIds.Contains(x.FacilityId));
    }

    /// <summary>
    /// The timesheets the caller may see (no tracking): staff with <c>TimesheetView</c> see all, a clinician
    /// with <c>TimesheetRecord</c> sees their own, and an approver with <c>TimesheetApprove</c> sees those at
    /// their facilities once submitted (a draft is still the clinician's private workspace).
    /// </summary>
    protected async Task<IQueryable<DbEntity.Timesheet>> VisibleTimesheets()
    {
        var caller = await GetCaller();
        var query = _context.Timesheet.AsNoTracking();

        if (RolePermissions.Has(caller.Role, PermissionConstants.TimesheetView))
            return query;

        if (caller.Role == UserRoleConstants.Clinician && RolePermissions.Has(caller.Role, PermissionConstants.TimesheetRecord))
        {
            var clinicianId = await GetCallerClinicianId();
            return query.Where(x => x.Assignment.ClinicianId == clinicianId);
        }

        if (caller.Role == UserRoleConstants.Approver && RolePermissions.Has(caller.Role, PermissionConstants.TimesheetApprove))
        {
            var facilityIds = await GetCallerFacilityIds();
            return query.Where(x => x.Status != TimesheetStatusConstants.Draft && facilityIds.Contains(x.Assignment.FacilityId));
        }

        throw new ForbiddenException();
    }
}

public abstract class DatabaseService : LoggerContainer
{
    protected readonly IUserContextService _userContextService;
    protected readonly DataContext _context;
    private readonly DisposableCollector _collector = new();

    protected DatabaseService(DataContext context, ILoggerFactory loggerFactory, IUserContextService userContextService)
        : base(loggerFactory)
    {
        _context = context.ThrowIfArgumentNull();
        _userContextService = userContextService.ThrowIfArgumentNull();
        _collector.Add(_logger.WithScope(new
        {
            userContextService.ScopeId,
            userContextService.TrackingId,
        }));
    }

    public IUserContextService UserContextService => _userContextService;

    /// <summary>
    /// The calling account, required to exist and be active. Read from the database on every call
    /// rather than carried in the bearer token, so disabling an account or changing its role takes
    /// effect on the next request instead of when the token expires.
    /// </summary>
    protected async Task<DbEntity.AppUser> GetCaller()
    {
        var user = await _context.AppUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId);

        if (user is null || !user.IsActive)
            throw new UnauthorizedException();

        return user;
    }

    /// <summary>The calling account, refused with a 403 unless its role holds <paramref name="permission"/>.</summary>
    protected async Task<DbEntity.AppUser> RequirePermission(PermissionConstants permission)
    {
        var user = await GetCaller();

        if (!RolePermissions.Has(user.Role, permission))
            throw new ForbiddenException();

        return user;
    }

    /// <summary>The <c>Clinician.Id</c> linked to the caller's account, or null when the caller is not a clinician.</summary>
    protected async Task<Guid?> GetCallerClinicianId()
    {
        return await _context.Clinician
            .AsNoTracking()
            .Where(x => x.AppUserId == _userContextService.UserId && x.IsActive)
            .Select(x => (Guid?)x.Id)
            .FirstOrDefaultAsync();
    }

    protected override void Dispose(bool disposing)
    {
        (_collector as IDisposable).Dispose();
        base.Dispose(disposing);
    }
}

/// <remarks>
/// Deliberately <b>not</b> <c>[ScopedLifetime]</c>. The API registers it by hand, once, and forwards
/// <c>IUserContextService</c> to that same instance (standards.md). An attribute here would make
/// <c>InstallServicesAllAssemblies</c> register it a second time, so the middleware would write the
/// caller onto one object and every service would read an empty id off another.
/// </remarks>
public class UserContextModel : BaseUserContextService
{
    public override bool HasUserValue => UserId != Guid.Empty;

    /// <summary>The request's <c>User-Agent</c> header, recorded with signatures.</summary>
    public string UserAgent { get; set; } = string.Empty;
}
