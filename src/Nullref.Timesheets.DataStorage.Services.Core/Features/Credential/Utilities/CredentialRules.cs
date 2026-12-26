using Nullref.Timesheets.Infrastructure;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Credential.Utilities;

/// <summary>A credential type a placement requires.</summary>
public sealed record CredentialNeed(Guid TypeId, string Name, bool RequiresState);

/// <summary>A credential a clinician holds, reduced to what decides whether it covers a day.</summary>
public sealed record CredentialHeld(Guid TypeId, string? State, DateOnly? Issued, DateOnly? Expires);

/// <summary>The first day a required credential did not cover, and why. <see cref="LastValid"/> is the latest expiry on file, for the message.</summary>
public sealed record CredentialGap(Guid TypeId, string Name, DateOnly Date, CredentialIssueKindConstants Kind, DateOnly? LastValid)
{
    public string Message => Kind == CredentialIssueKindConstants.Missing
        ? $"{Name} is not on file, so the shift on {Date:yyyy-MM-dd} is not covered."
        : LastValid is { } last && last < Date
            ? $"{Name} expired on {last:yyyy-MM-dd}, so the shift on {Date:yyyy-MM-dd} is not covered."
            : $"{Name} was not yet valid on {Date:yyyy-MM-dd}.";
}

/// <summary>
/// Which required credentials did not cover the days worked (PLAN.md Step 38). Pure: the gate in <c>TimesheetService.Submit</c>, the
/// <c>credentialIssues</c> on a timesheet and the tests all use this one function.
/// </summary>
public static class CredentialRules
{
    /// <summary>The reminder thresholds, in days before expiry.</summary>
    public static readonly int[] ReminderDays = [30, 14, 7];

    /// <summary>One gap per required type, for the earliest worked day it did not cover. A credential for the wrong state does not count for a state-specific type.</summary>
    public static List<CredentialGap> Gaps(IEnumerable<DateOnly> workedDays, IEnumerable<CredentialNeed> needs, IEnumerable<CredentialHeld> held, string facilityState)
    {
        var days = workedDays.Distinct().Order().ToList();
        var heldList = held.ToList();
        var gaps = new List<CredentialGap>();

        foreach (var need in needs.DistinctBy(x => x.TypeId).OrderBy(x => x.Name))
        {
            var candidates = heldList
                .Where(h => h.TypeId == need.TypeId
                    && (!need.RequiresState || string.Equals(h.State, facilityState, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            foreach (var day in days)
            {
                if (candidates.Any(h => Covers(h, day)))
                    continue;

                var kind = candidates.Count == 0 ? CredentialIssueKindConstants.Missing : CredentialIssueKindConstants.Expired;
                var last = candidates.Where(h => h.Expires is not null).Select(h => h.Expires).Max();
                gaps.Add(new CredentialGap(need.TypeId, need.Name, day, kind, last));
                break;
            }
        }

        return gaps;
    }

    public static bool Covers(CredentialHeld credential, DateOnly day)
        => (credential.Issued is null || credential.Issued <= day) && (credential.Expires is null || credential.Expires >= day);

    /// <summary>The worked days of a timesheet's effective shifts, as the facility's local dates.</summary>
    public static List<DateOnly> WorkedDays(IEnumerable<DbEntity.ShiftEntry> entries, string timeZoneId)
    {
        var zone = NodaTime.DateTimeZoneProviders.Tzdb[timeZoneId];
        return DerivedTotals.Effective(entries)
            .Select(x => FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(x.StartTimestamp), zone).Date.ToDateOnly())
            .Distinct().Order().ToList();
    }
}
