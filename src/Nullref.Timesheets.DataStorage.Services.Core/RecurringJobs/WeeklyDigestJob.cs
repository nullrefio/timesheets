using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.RecurringJobs;

/// <summary>
/// Emails the one-page business digest (PLAN.md step 45) on Monday morning, 07:00 agency time. Goes to every active administrator who has not
/// switched it off, and to other staff who switched it on in their notification settings. The job runs every hour (cron is UTC and the agency's
/// zone has daylight saving); it acts on the first run at or after 07:00 on a Monday and sends each person one per Monday, so a restart or a
/// second host in the same hour sends nothing twice. A job that was down the whole Monday sends nothing late.
/// </summary>
[ScopedLifetime]
public class WeeklyDigestJob : RecurringJobBase
{
    public static readonly LocalTime SendAt = new(7, 0);

    private readonly IDigestSender _sender;
    private readonly InvoiceSettings _agency;

    public WeeklyDigestJob(IServiceConfiguration serviceConfiguration, IDigestSender sender, InvoiceSettings agency)
        : base(serviceConfiguration)
    {
        _sender = sender.ThrowIfArgumentNull();
        _agency = agency.ThrowIfArgumentNull();
    }

    // Every hour on the hour.
    public override string CronExpression => "0 0 * * * *";

    public override async Task Process()
    {
        var sent = await Send();
        _logger.LogInformation("Weekly digest: {Count} sent.", sent);
    }

    /// <summary>Sends this Monday's digests that have not gone yet and returns how many were queued.</summary>
    public async Task<int> Send()
    {
        var zone = DateTimeZoneProviders.Tzdb.GetZoneOrNull(_agency.TimeZoneId) ?? DateTimeZone.Utc;
        var local = FacilityCalendar.ToLocal(FacilityCalendar.FromUtc(_dateService.CurrentDate), zone);
        if (local.DayOfWeek != IsoDayOfWeek.Monday || local.TimeOfDay < SendAt)
            return 0;

        var since = local.Date.At(SendAt).InZoneLeniently(zone).ToDateTimeUtc();
        var users = await _context.AppUser.AsNoTracking()
            .Where(x => x.IsActive && DigestRoles.All.Contains(x.Role))
            .ToListAsync();
        var wanted = await _context.NotificationPreference.AsNoTracking()
            .Where(x => x.Kind == NotificationKindConstants.WeeklyDigest)
            .ToDictionaryAsync(x => x.AppUserId, x => x.EmailOn);
        var already = (await _context.NotificationMessage.AsNoTracking()
                .Where(x => x.Kind == NotificationKindConstants.WeeklyDigest && x.RelatedEntityType == DigestMessages.Scheduled && x.QueuedTimestamp >= since && x.RecipientUserId != null)
                .Select(x => x.RecipientUserId!.Value)
                .ToListAsync())
            .ToHashSet();

        var sent = 0;
        foreach (var user in users)
        {
            var on = wanted.TryGetValue(user.Id, out var chosen) ? chosen : user.Role == UserRoleConstants.Admin;
            if (!on || already.Contains(user.Id))
                continue;

            await _sender.Send(user, requested: false);
            sent++;
        }

        return sent;
    }
}
