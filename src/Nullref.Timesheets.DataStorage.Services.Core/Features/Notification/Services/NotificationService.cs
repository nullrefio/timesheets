using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Templates;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Utilities;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;

/// <summary>Who to tell, what about, and the values the words need.</summary>
public sealed class NotificationRequest
{
    public NotificationKindConstants Kind { get; init; }

    /// <summary>The account to tell, when there is one. Its phone number, consent and preferences decide the channels.</summary>
    public Guid? RecipientUserId { get; init; }

    /// <summary>The address to write to. When <see cref="RecipientUserId"/> is set, the account's own sign-in address wins.</summary>
    public string? Email { get; init; }

    public string Name { get; init; } = string.Empty;

    /// <summary>Other addresses copied on the email (not on a text). Typically the other billing contacts of a facility.</summary>
    public IReadOnlyList<string> Cc { get; init; } = [];

    public NotificationData Data { get; init; } = new();

    /// <summary>What the message is about, so a timesheet's history can list its messages.</summary>
    public string? RelatedEntityType { get; init; }

    /// <summary>True when the person asked for this message just now ("send me one now"): it goes by email whatever they chose for the kind.</summary>
    public bool Requested { get; init; }

    public Guid? RelatedEntityId { get; init; }
}

/// <summary>
/// The one seam through which the system tells a person something (an approval request, a reminder, a decision). Services call this and never send mail themselves.
/// </summary>
/// <remarks>
/// Internal to the service layer: not exposed through a controller, so the methods carry no <c>[QueryMethod]</c>/<c>[CommandMethod]</c>.
/// <see cref="Send"/> only writes rows (the dispatch job hands them to the providers) and never throws: a message that cannot be stored must not undo the approval it announces.
/// </remarks>
public interface INotificationService
{
    Task Send(NotificationRequest request);
}

/// <summary>
/// Renders the kind's template for each channel the recipient has open, stores one <c>notification_message</c> per channel and returns.
/// </summary>
/// <remarks>
/// <para>Email goes unless the person turned it off for that kind. A text goes only when the account has a phone number, has opted in, and has texts on for the kind.</para>
/// <para>
/// In <c>Capture</c> mode, and for any recipient whose address is on a suppressed domain, the row is stored as <c>Stored</c>: it shows in the in-app
/// inbox and is never handed to a provider. Otherwise it is <c>Pending</c> for <see cref="NotificationDispatcher"/>.
/// </para>
/// <para>
/// The body of an approval request contains the live approval link (a bearer credential), so a stored message is readable only by its recipient and an Admin.
/// </para>
/// </remarks>
[ScopedLifetime]
public class NotificationService : ServiceBase, INotificationService
{
    private readonly NotificationSettings _settings;
    private readonly InvoiceSettings _agency;

    public NotificationService(IServiceConfiguration serviceConfiguration, NotificationSettings settings, InvoiceSettings agency)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
        _agency = agency.ThrowIfArgumentNull();
    }

    public async Task Send(NotificationRequest request)
    {
        var added = new List<DbEntity.NotificationMessage>();
        try
        {
            var user = request.RecipientUserId is { } id
                ? await _context.AppUser.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id)
                : string.IsNullOrWhiteSpace(request.Email)
                    ? null
                    : await _context.AppUser.AsNoTracking().FirstOrDefaultAsync(x => x.Email == request.Email);

            if (user is { IsActive: false })
                return;

            var email = user?.Email ?? request.Email;
            var name = string.IsNullOrWhiteSpace(request.Name) ? user?.DisplayName ?? string.Empty : request.Name;
            var (defaultEmail, defaultSms) = NotificationDefaults.For(request.Kind, user?.Role);
            var emailOn = defaultEmail;
            var smsOn = defaultSms;

            if (user is not null)
            {
                var preference = await _context.NotificationPreference.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.AppUserId == user.Id && x.Kind == request.Kind);
                if (preference is not null)
                {
                    emailOn = preference.EmailOn;
                    smsOn = preference.SmsOn;
                }
            }

            // Account-security messages always reach the person by email, and so does a message the person asked for just now.
            if (NotificationDefaults.IsLocked(request.Kind) || request.Requested)
                emailOn = true;

            var rendered = NotificationTemplates.Render(request.Kind, request.Data, _agency);
            var now = _dateService.CurrentDate;
            var suppressed = !_settings.IsLive || email is null || _settings.IsSuppressed(email);

            if (emailOn && !string.IsNullOrWhiteSpace(email))
            {
                added.Add(NewMessage(request, user?.Id, name, email, NotificationChannelConstants.Email, rendered.Subject, rendered.Html, rendered.Text, suppressed, now, request.Cc));
            }

            if (smsOn && rendered.Sms is not null && user is { PhoneE164: not null, SmsOptInTimestamp: not null })
            {
                added.Add(NewMessage(request, user.Id, name, user.PhoneE164, NotificationChannelConstants.Sms, rendered.Subject, null, rendered.Sms, suppressed, now));
            }

            if (added.Count == 0)
                return;

            _context.NotificationMessage.AddRange(added);
            await _context.SaveChangesAsync();
        }
        catch (Exception exception)
        {
            // The announcement is best effort; the approval it announces is already committed.
            _logger.LogError(exception, "Could not store the {Kind} notification for {Recipient}.", request.Kind, request.Name);
            foreach (var message in added)
                _context.Entry(message).State = EntityState.Detached;
        }
    }

    private static string Truncate(string value, int length) => value.Length <= length ? value : value[..length];

    private static DbEntity.NotificationMessage NewMessage(
        NotificationRequest request, Guid? userId, string name, string address, NotificationChannelConstants channel,
        string subject, string? html, string text, bool storedOnly, DateTime now, IReadOnlyList<string>? cc = null)
        => new()
        {
            QueuedTimestamp = now,
            Kind = request.Kind,
            Channel = channel,
            RecipientUserId = userId,
            RecipientName = name,
            RecipientAddress = address,
            Subject = subject.Length > DbEntity.NotificationMessage.MaxLengthValues.Subject ? subject[..DbEntity.NotificationMessage.MaxLengthValues.Subject] : subject,
            CcAddresses = cc is { Count: > 0 } ? Truncate(string.Join(";", cc), DbEntity.NotificationMessage.MaxLengthValues.CcAddresses) : null,
            HtmlBody = html,
            TextBody = text,
            RelatedEntityType = request.RelatedEntityType,
            RelatedEntityId = request.RelatedEntityId,
            DeliveryStatus = storedOnly ? NotificationDeliveryStatusConstants.Stored : NotificationDeliveryStatusConstants.Pending,
            NextAttemptTimestamp = storedOnly ? null : now,
            ProviderStatus = storedOnly ? "stored" : null,
        };
}
