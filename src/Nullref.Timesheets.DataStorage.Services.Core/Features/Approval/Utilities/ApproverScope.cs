namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Utilities;

/// <summary>
/// Who may decide a facility's timesheets: the active approvers linked to it, plus anyone an approver has handed over to for a date
/// window ("out of office"). One place, so the signed-in path, the emailed-link path, the requester and the text reply cannot disagree.
/// </summary>
public static class ApproverScope
{
    /// <summary>The facilities a person approves for today: their own links, and those of approvers who delegated to them for a window that includes today.</summary>
    public static async Task<List<Guid>> FacilitiesFor(DataContext context, Guid userId, DateOnly today)
    {
        var own = await context.FacilityApprover
            .AsNoTracking()
            .Where(x => x.AppUserId == userId && x.IsActive)
            .Select(x => x.FacilityId)
            .ToListAsync();

        var delegated = await (
                from d in context.ApproverDelegation.AsNoTracking()
                join fa in context.FacilityApprover.AsNoTracking() on d.FromUserId equals fa.AppUserId
                where d.ToUserId == userId && d.StartDate <= today && d.EndDate >= today
                    && fa.IsActive && (d.FacilityId == null || d.FacilityId == fa.FacilityId)
                select fa.FacilityId)
            .ToListAsync();

        return own.Union(delegated).ToList();
    }

    public static async Task<bool> Covers(DataContext context, Guid userId, Guid facilityId, DateOnly today)
        => (await FacilitiesFor(context, userId, today)).Contains(facilityId);

    /// <summary>
    /// The active accounts to ask about a facility's timesheet. Primary approvers and whoever stands in for them today; backups too when
    /// <paramref name="includeBackups"/> is set, or when the facility has no primary at all.
    /// </summary>
    public static async Task<List<Guid>> UsersFor(DataContext context, Guid facilityId, DateOnly today, bool includeBackups)
    {
        var links = await context.FacilityApprover
            .AsNoTracking()
            .Where(x => x.FacilityId == facilityId && x.IsActive && x.AppUser.IsActive)
            .Select(x => new { x.AppUserId, x.IsBackup })
            .ToListAsync();

        var asked = links.Where(x => !x.IsBackup).Select(x => x.AppUserId).ToList();
        if (includeBackups || asked.Count == 0)
            asked = links.Select(x => x.AppUserId).ToList();

        var standIns = await (
                from d in context.ApproverDelegation.AsNoTracking()
                where d.StartDate <= today && d.EndDate >= today && d.ToUser.IsActive
                    && (d.FacilityId == null || d.FacilityId == facilityId)
                select new { d.FromUserId, d.ToUserId })
            .ToListAsync();

        return asked.Concat(standIns.Where(x => asked.Contains(x.FromUserId)).Select(x => x.ToUserId)).Distinct().ToList();
    }
}
