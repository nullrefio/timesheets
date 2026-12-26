using Nullref.Timesheets.DataStorage.Services.Core.Features.Digest.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Invoice.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Senders;
using Nullref.Timesheets.DataStorage.Services.Core.Features.TimesheetBackup.Services;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;

/// <summary>Hands pending stored messages to the email and text providers.</summary>
public interface INotificationDispatcher
{
    /// <summary>Tries every pending message that is due. Returns how many the providers accepted.</summary>
    Task<int> DispatchPending();
}

/// <summary>
/// Sends what <see cref="NotificationService"/> stored, with retry and backoff: a failed attempt is tried again after 1, 5, 15 and 60 minutes,
/// then the message is marked <c>Failed</c>. A message for a suppressed domain, or with no provider configured, is left as <c>Stored</c> (not an error).
/// </summary>
/// <remarks>
/// A sender that throws or fails never affects the approval that created the message: this runs from a recurring job, long after the approval was committed.
/// </remarks>
[ScopedLifetime]
public class NotificationDispatcher : ServiceBase, INotificationDispatcher
{
    public const int MaxAttempts = 5;
    private const int BatchSize = 50;

    private static readonly int[] s_backoffMinutes = [1, 5, 15, 60];

    private readonly IEmailSender _emailSender;
    private readonly ISmsSender _smsSender;
    private readonly NotificationSettings _settings;
    private readonly ITimesheetBackupAttachments _backups;
    private readonly IInvoiceAttachments _invoices;
    private readonly IDigestAttachments _digests;

    public NotificationDispatcher(IServiceConfiguration serviceConfiguration, IEmailSender emailSender, ISmsSender smsSender, NotificationSettings settings, ITimesheetBackupAttachments backups, IInvoiceAttachments invoices, IDigestAttachments digests)
        : base(serviceConfiguration)
    {
        _invoices = invoices.ThrowIfArgumentNull();
        _digests = digests.ThrowIfArgumentNull();
        _backups = backups.ThrowIfArgumentNull();
        _emailSender = emailSender.ThrowIfArgumentNull();
        _smsSender = smsSender.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<int> DispatchPending()
    {
        var now = _dateService.CurrentDate;
        var due = await _context.NotificationMessage
            .Where(x => x.DeliveryStatus == NotificationDeliveryStatusConstants.Pending && x.NextAttemptTimestamp <= now)
            .OrderBy(x => x.NextAttemptTimestamp)
            .Take(BatchSize)
            .ToListAsync();

        var sent = 0;
        foreach (var message in due)
        {
            SendResult result;
            try
            {
                result = IsSuppressed(message)
                    ? SendResult.Unconfigured()
                    : message.Channel == NotificationChannelConstants.Sms
                        ? await _smsSender.Send(message.RecipientAddress, message.TextBody)
                        : await _emailSender.Send(message.RecipientAddress, message.RecipientName, message.Subject, message.HtmlBody ?? string.Empty, message.TextBody, await AttachmentsFor(message), CcOf(message));
            }
            catch (Exception exception)
            {
                result = SendResult.Failure(exception.Message);
            }

            message.AttemptCount++;

            if (result.Accepted)
            {
                message.DeliveryStatus = NotificationDeliveryStatusConstants.Sent;
                message.SentTimestamp = now;
                message.NextAttemptTimestamp = null;
                message.ProviderMessageId = result.ProviderMessageId;
                message.ProviderStatus = result.ProviderStatus;
                message.LastError = null;
                sent++;
            }
            else if (result.NotConfigured)
            {
                message.DeliveryStatus = NotificationDeliveryStatusConstants.Stored;
                message.NextAttemptTimestamp = null;
                message.ProviderStatus = result.ProviderStatus;
            }
            else if (message.AttemptCount >= MaxAttempts)
            {
                message.DeliveryStatus = NotificationDeliveryStatusConstants.Failed;
                message.NextAttemptTimestamp = null;
                message.ProviderStatus = result.ProviderStatus;
                message.LastError = result.Error;
                _logger.LogWarning("Message {MessageId} failed after {Attempts} attempts: {Error}", message.Id, message.AttemptCount, result.Error);
            }
            else
            {
                message.NextAttemptTimestamp = now.AddMinutes(s_backoffMinutes[Math.Min(message.AttemptCount - 1, s_backoffMinutes.Length - 1)]);
                message.LastError = result.Error;
            }
        }

        if (due.Count > 0)
            await _context.SaveChangesAsync();

        return sent;
    }

    /// <summary>
    /// What goes with an email. An issued-invoice email carries the timesheet backup PDF of the invoice, rendered now so it shows the
    /// signatures as they stand. A render failure sends the email without it rather than holding up the invoice.
    /// </summary>
    private async Task<IReadOnlyList<EmailAttachment>?> AttachmentsFor(DbEntity.NotificationMessage message)
    {
        if (message is { Kind: NotificationKindConstants.WeeklyDigest, RecipientUserId: { } digestUserId })
        {
            try
            {
                var digest = await _digests.ForUser(digestUserId);
                return digest is null ? null : [new EmailAttachment(digest.Value.FileName, "application/pdf", digest.Value.Content)];
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "The weekly digest PDF for {UserId} could not be rendered; the email goes without it", digestUserId);
                return null;
            }
        }

        if (message is not { Kind: NotificationKindConstants.InvoiceIssued or NotificationKindConstants.InvoiceReminder, RelatedEntityType: "Invoice", RelatedEntityId: { } invoiceId })
            return null;

        var files = new List<EmailAttachment>();
        try
        {
            var invoice = await _invoices.ForInvoice(invoiceId);
            if (invoice is not null)
                files.Add(new EmailAttachment(invoice.FileName, "application/pdf", invoice.Content));
        }
        catch (Exception exception)
        {
            _logger.LogWarning(exception, "Invoice {InvoiceId} could not be rendered; the email goes without it", invoiceId);
        }

        // The reminder carries the invoice only: the facility already has the timesheets from the first email.
        if (message.Kind == NotificationKindConstants.InvoiceIssued)
        {
            try
            {
                var pdf = await _backups.ForInvoice(invoiceId);
                if (pdf is not null)
                    files.Add(new EmailAttachment(pdf.FileName, "application/pdf", pdf.Content));
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "The timesheet backup for invoice {InvoiceId} could not be rendered; the email goes without it", invoiceId);
            }
        }

        return files.Count == 0 ? null : files;
    }

    private static IReadOnlyList<string>? CcOf(DbEntity.NotificationMessage message)
        => string.IsNullOrWhiteSpace(message.CcAddresses)
            ? null
            : message.CcAddresses.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>The domain filter again at send time, in case the setting changed after the message was stored. A text follows its account's address.</summary>
    private bool IsSuppressed(DbEntity.NotificationMessage message)
    {
        if (!_settings.IsLive)
            return true;

        if (message.Channel == NotificationChannelConstants.Email)
            return _settings.IsSuppressed(message.RecipientAddress);

        var email = message.RecipientUserId is { } id
            ? _context.AppUser.AsNoTracking().Where(x => x.Id == id).Select(x => x.Email).FirstOrDefault()
            : null;
        return email is null || _settings.IsSuppressed(email);
    }
}
