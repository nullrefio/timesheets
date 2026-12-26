using Nullref.Common.ModelBases.Exceptions;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Approval.Services;
using Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Models;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Services;

public interface ITwilioWebhookService
{
    [CommandMethod]
    Task UpdateStatus(UpdateTwilioStatusModel model);
    [CommandMethod]
    Task<TwilioReplyModel> ReceiveReply(ReceiveTwilioReplyModel model);
}

/// <summary>
/// Twilio's delivery-status callback. Anonymous, so the <c>X-Twilio-Signature</c> over the exact URL and form fields is the credential; a request that is not
/// signed correctly, or arrives while Twilio is not configured, is a uniform 404. The matching message gets Twilio's status word, and a failure is recorded.
/// </summary>
[ScopedLifetime]
public class TwilioWebhookService : ServiceBase, ITwilioWebhookService
{
    private readonly NotificationSettings _settings;
    private readonly IApprovalTextReplier _textReplier;

    public TwilioWebhookService(IServiceConfiguration serviceConfiguration, NotificationSettings settings, IApprovalTextReplier textReplier)
        : base(serviceConfiguration)
    {
        _settings = settings.ThrowIfArgumentNull();
        _textReplier = textReplier.ThrowIfArgumentNull();
    }

    /// <summary>
    /// A text received on the sending number. Signed the same way as the status callback; unsigned is a uniform 404. Only a YES from an approver
    /// who agreed to texts does anything (<see cref="IApprovalTextReplier"/>); everything else, including STOP which Twilio handles itself, gets no reply.
    /// </summary>
    public async Task<TwilioReplyModel> ReceiveReply(ReceiveTwilioReplyModel model)
    {
        model.Validate();
        var twilio = _settings.Twilio;
        if (string.IsNullOrEmpty(twilio.AuthToken))
            throw new EntityNotFoundException("Twilio");

        var url = string.IsNullOrWhiteSpace(twilio.InboundUrl) ? model.Url : twilio.InboundUrl;
        if (!TwilioSignature.IsValid(twilio.AuthToken, url, model.Form, model.Signature))
            throw new EntityNotFoundException("Twilio");

        model.Form.TryGetValue("From", out var from);
        model.Form.TryGetValue("Body", out var body);
        var reply = await _textReplier.Reply(from ?? string.Empty, body ?? string.Empty);
        return new TwilioReplyModel { Message = reply };
    }

    public async Task UpdateStatus(UpdateTwilioStatusModel model)
    {
        model.Validate();
        var twilio = _settings.Twilio;
        if (string.IsNullOrEmpty(twilio.AuthToken))
            throw new EntityNotFoundException("Twilio");

        // Twilio signs the URL it was given, so a configured public callback URL wins over whatever the proxy made of the request.
        var url = string.IsNullOrWhiteSpace(twilio.StatusCallbackUrl) ? model.Url : twilio.StatusCallbackUrl;
        if (!TwilioSignature.IsValid(twilio.AuthToken, url, model.Form, model.Signature))
            throw new EntityNotFoundException("Twilio");

        if (!model.Form.TryGetValue("MessageSid", out var sid) || !model.Form.TryGetValue("MessageStatus", out var status))
            return;

        var message = await _context.NotificationMessage.FirstOrDefaultAsync(x => x.ProviderMessageId == sid);
        if (message is null)
            return;

        message.ProviderStatus = status.Length > DbEntity.NotificationMessage.MaxLengthValues.ProviderStatus
            ? status[..DbEntity.NotificationMessage.MaxLengthValues.ProviderStatus]
            : status;

        if (status is "failed" or "undelivered")
        {
            message.DeliveryStatus = NotificationDeliveryStatusConstants.Failed;
            message.LastError = model.Form.TryGetValue("ErrorCode", out var code) ? $"Twilio error {code}" : "Twilio could not deliver the message.";
        }

        await _context.SaveChangesAsync();
    }
}
