using NodaTime;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Models;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Utilities;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Services;

/// <summary>The digest as an email attachment. Internal: not an API operation.</summary>
public interface IDigestAttachments
{
    /// <returns>The PDF as that person's role sees it, or null when the account is gone.</returns>
    Task<(string FileName, byte[] Content)?> ForUser(Guid userId);
}

/// <summary>Writes the digest email for one person. Internal: not an API operation.</summary>
public interface IDigestSender
{
    /// <summary>Queues the digest for the account. <paramref name="requested"/> sends it even when the person has the weekly digest switched off.</summary>
    Task<DigestModel> Send(DbEntity.AppUser user, bool requested);
}

/// <summary>What a digest message is stored against, so the Monday job can tell whether one already went this week.</summary>
public static class DigestMessages
{
    public const string Scheduled = "WeeklyDigest";
    public const string Requested = "WeeklyDigestNow";
}

[ScopedLifetime]
public class DigestSender : ServiceBase, IDigestSender, IDigestAttachments
{
    private readonly IDigestBuilder _builder;
    private readonly IDigestPdfRenderer _renderer;
    private readonly INotificationService _notifications;
    private readonly InvoiceSettings _agency;

    public DigestSender(IServiceConfiguration serviceConfiguration, IDigestBuilder builder, IDigestPdfRenderer renderer, INotificationService notifications, InvoiceSettings agency)
        : base(serviceConfiguration)
    {
        _builder = builder.ThrowIfArgumentNull();
        _renderer = renderer.ThrowIfArgumentNull();
        _notifications = notifications.ThrowIfArgumentNull();
        _agency = agency.ThrowIfArgumentNull();
    }

    public async Task<DigestModel> Send(DbEntity.AppUser user, bool requested)
    {
        var digest = await _builder.Build(user.Role);
        var (intro, preheader, highlights) = DigestBuilder.Words(digest);
        await _notifications.Send(new NotificationRequest
        {
            Kind = NotificationKindConstants.WeeklyDigest,
            RecipientUserId = user.Id,
            Name = user.DisplayName,
            Requested = requested,
            RelatedEntityType = requested ? DigestMessages.Requested : DigestMessages.Scheduled,
            Data = new NotificationData()
                .With("weekLabel", digest.WeekLabel)
                .With("preheader", preheader)
                .With("intro", intro)
                .With("highlights", highlights)
                .With("url", digest.OverviewUrl),
        });
        return digest;
    }

    public async Task<(string FileName, byte[] Content)?> ForUser(Guid userId)
    {
        var user = await _context.AppUser.AsNoTracking().FirstOrDefaultAsync(x => x.Id == userId);
        if (user is null)
            return null;

        var digest = await _builder.Build(user.Role);
        var today = _dateService.CurrentDate.ToLocalDate();
        var monday = today.PlusDays(-(int)(today.DayOfWeek == IsoDayOfWeek.Sunday ? 6 : (int)today.DayOfWeek - 1));
        return ($"weekly-digest-{monday:yyyy-MM-dd}.pdf", _renderer.Render(digest, _agency.AgencyName));
    }
}
