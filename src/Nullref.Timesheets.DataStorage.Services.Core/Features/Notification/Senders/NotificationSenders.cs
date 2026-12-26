using System.Net.Http.Headers;
using Microsoft.Extensions.DependencyInjection;
using System.Text;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Nullref.Timesheets.DataStorage.Services.Core.Features.Notification.Senders;

/// <summary>What a provider said about one message.</summary>
/// <param name="Accepted">The provider took it.</param>
/// <param name="NotConfigured">There is no provider set up, so the message stays in the inbox only. Not an error.</param>
/// <param name="ProviderMessageId">The provider's own id, for the status callback.</param>
/// <param name="ProviderStatus">The provider's status word at the time (<c>queued</c>, <c>sent</c>).</param>
/// <param name="Error">Why it was refused, when it was.</param>
public sealed record SendResult(bool Accepted, bool NotConfigured, string? ProviderMessageId, string? ProviderStatus, string? Error)
{
    public static SendResult Ok(string? id, string status) => new(true, false, id, status, null);
    public static SendResult Unconfigured() => new(false, true, null, "not-configured", null);
    public static SendResult Failure(string error) => new(false, false, null, "failed", error.Length > 500 ? error[..500] : error);
}

/// <summary>A file sent with an email.</summary>
public sealed record EmailAttachment(string FileName, string ContentType, byte[] Content);

/// <summary>Hands an email to the provider. Implementations return a result instead of throwing for anything a provider can say.</summary>
public interface IEmailSender
{
    Task<SendResult> Send(string toAddress, string toName, string subject, string html, string text, IReadOnlyList<EmailAttachment>? attachments = null, IReadOnlyList<string>? cc = null, CancellationToken cancellationToken = default);
}

/// <summary>Hands a text message to the provider.</summary>
public interface ISmsSender
{
    Task<SendResult> Send(string toE164, string body, CancellationToken cancellationToken = default);
}

/// <summary>
/// Amazon SES over SMTP submission (STARTTLS, port 587) through MailKit, so the provider can be swapped by changing the host. Sends HTML with a plain-text alternative.
/// </summary>
public class SesEmailSender : IEmailSender
{
    private readonly NotificationSettings _settings;

    public SesEmailSender(NotificationSettings settings)
    {
        _settings = settings.ThrowIfArgumentNull();
    }

    public async Task<SendResult> Send(string toAddress, string toName, string subject, string html, string text, IReadOnlyList<EmailAttachment>? attachments = null, IReadOnlyList<string>? cc = null, CancellationToken cancellationToken = default)
    {
        var smtp = _settings.Smtp;
        if (!smtp.IsConfigured)
            return SendResult.Unconfigured();

        try
        {
            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(smtp.FromName, smtp.FromAddress));
            message.To.Add(new MailboxAddress(toName, toAddress));
            foreach (var address in cc ?? [])
                message.Cc.Add(MailboxAddress.Parse(address));
            message.Subject = subject;
            var body = new BodyBuilder { HtmlBody = html, TextBody = text };
            foreach (var file in attachments ?? [])
                body.Attachments.Add(file.FileName, file.Content, ContentType.Parse(file.ContentType));
            message.Body = body.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(smtp.Host, smtp.Port, smtp.Port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls, cancellationToken);
            if (!string.IsNullOrEmpty(smtp.Username))
                await client.AuthenticateAsync(smtp.Username, smtp.Password, cancellationToken);

            // SES answers "Ok <message id>".
            var response = await client.SendAsync(message, cancellationToken);
            await client.DisconnectAsync(true, cancellationToken);

            var id = response?.StartsWith("Ok ", StringComparison.OrdinalIgnoreCase) == true ? response[3..].Trim() : message.MessageId;
            return SendResult.Ok(id, "sent");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return SendResult.Failure(exception.Message);
        }
    }
}

/// <summary>
/// Twilio's Messaging API over plain <see cref="HttpClient"/> (no SDK): <c>POST /2010-04-01/Accounts/{sid}/Messages.json</c> with basic auth.
/// // TODO(next-phase): A2P 10DLC brand and campaign registration before live US SMS.
/// </summary>
public class TwilioSmsSender : ISmsSender
{
    public const string HttpClientName = "twilio";

    private readonly NotificationSettings _settings;
    private readonly IHttpClientFactory _httpClientFactory;

    public TwilioSmsSender(NotificationSettings settings, IHttpClientFactory httpClientFactory)
    {
        _settings = settings.ThrowIfArgumentNull();
        _httpClientFactory = httpClientFactory.ThrowIfArgumentNull();
    }

    public async Task<SendResult> Send(string toE164, string body, CancellationToken cancellationToken = default)
    {
        var twilio = _settings.Twilio;
        if (!twilio.IsConfigured)
            return SendResult.Unconfigured();

        try
        {
            var form = new List<KeyValuePair<string, string>> { new("To", toE164), new("Body", body) };
            if (!string.IsNullOrWhiteSpace(twilio.MessagingServiceSid))
                form.Add(new("MessagingServiceSid", twilio.MessagingServiceSid));
            else
                form.Add(new("From", twilio.FromNumber));
            if (!string.IsNullOrWhiteSpace(twilio.StatusCallbackUrl))
                form.Add(new("StatusCallback", twilio.StatusCallbackUrl));

            using var request = new HttpRequestMessage(HttpMethod.Post, $"https://api.twilio.com/2010-04-01/Accounts/{Uri.EscapeDataString(twilio.AccountSid)}/Messages.json")
            {
                Content = new FormUrlEncodedContent(form),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{twilio.AccountSid}:{twilio.AuthToken}")));

            var client = _httpClientFactory.CreateClient(HttpClientName);
            using var response = await client.SendAsync(request, cancellationToken);
            var json = await response.Content.ReadAsStringAsync(cancellationToken);

            if (!response.IsSuccessStatusCode)
                return SendResult.Failure($"Twilio answered {(int)response.StatusCode}: {json}");

            using var document = System.Text.Json.JsonDocument.Parse(json);
            var sid = document.RootElement.TryGetProperty("sid", out var s) ? s.GetString() : null;
            var status = document.RootElement.TryGetProperty("status", out var st) ? st.GetString() : "queued";
            return SendResult.Ok(sid, status ?? "queued");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return SendResult.Failure(exception.Message);
        }
    }
}

/// <summary>
/// Registers the real email and text senders and the named HTTP client the text sender uses. Called by every host that resolves
/// <see cref="Services.INotificationDispatcher"/>; a test replaces the two interfaces with fakes afterwards.
/// </summary>
public static class NotificationSenderRegistration
{
    public static IServiceCollection AddNotificationSenders(this IServiceCollection services)
    {
        services.AddScoped<IEmailSender, SesEmailSender>();
        services.AddScoped<ISmsSender, TwilioSmsSender>();
        services.AddHttpClient(TwilioSmsSender.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(20));
        return services;
    }
}
