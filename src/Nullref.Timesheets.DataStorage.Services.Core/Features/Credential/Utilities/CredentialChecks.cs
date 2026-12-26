namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Utilities;

/// <summary>Loads what <see cref="CredentialRules"/> needs for a timesheet. Nothing here saves.</summary>
public static class CredentialChecks
{
    /// <summary>The credential types an assignment requires: its facility's defaults plus its own.</summary>
    public static async Task<List<CredentialNeed>> Needs(DataContext context, Guid assignmentId, Guid facilityId)
    {
        return await context.CredentialRequirement.AsNoTracking()
            .Where(x => x.FacilityId == facilityId || x.AssignmentId == assignmentId)
            .Where(x => x.CredentialType.IsActive)
            .Select(x => new CredentialNeed(x.CredentialTypeId, x.CredentialType.Name, x.CredentialType.RequiresState))
            .ToListAsync();
    }

    /// <summary>The gaps on a timesheet whose assignment, facility and shift entries are loaded.</summary>
    public static async Task<List<CredentialGap>> Gaps(DataContext context, DbEntity.Timesheet timesheet)
    {
        var assignment = timesheet.Assignment;
        var facility = assignment.Facility;

        var needs = await Needs(context, assignment.Id, facility.Id);
        if (needs.Count == 0)
            return [];

        var days = CredentialRules.WorkedDays(timesheet.ShiftEntryList, facility.TimeZoneId);
        if (days.Count == 0)
            return [];

        var typeIds = needs.Select(x => x.TypeId).ToList();
        var held = await context.ClinicianCredential.AsNoTracking()
            .Where(x => x.ClinicianId == assignment.ClinicianId && typeIds.Contains(x.CredentialTypeId))
            .Select(x => new CredentialHeld(x.CredentialTypeId, x.State, x.IssuedDate, x.ExpiresDate))
            .ToListAsync();

        return CredentialRules.Gaps(days, needs, held, facility.State);
    }
}
