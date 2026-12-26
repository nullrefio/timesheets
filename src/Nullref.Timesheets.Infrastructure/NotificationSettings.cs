namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>Notification</c> configuration section (next-phase plan, step 28). Every message is stored and shows in the
/// recipient's in-app inbox in both modes; <see cref="Live"/> also hands it to the email and text providers.
/// </summary>
public class NotificationSettings
{
    public const string Live = "Live";
    public const string Capture = "Capture";

    /// <summary><c>Live</c> or <c>Capture</c>. Capture is the default so a fresh checkout never sends anything.</summary>
    public string Mode { get; set; } = Capture;

    /// <summary>
    /// Recipients on these domains are stored only, never handed to a provider, so seeded demo users never bounce.
    /// </summary>
    public List<string> SuppressedDomains { get; set; } = ["example.test"];

    /// <summary>The origin short links use, e.g. <c>https://timesheets.cc</c>. Falls back to the approval-link website base URL.</summary>
    public string ShortLinkBaseUrl { get; set; } = string.Empty;

    public SmtpSettings Smtp { get; set; } = new();

    public TwilioSettings Twilio { get; set; } = new();

    public bool IsLive => string.Equals(Mode, Live, StringComparison.OrdinalIgnoreCase);

    /// <summary>True when <paramref name="email"/> belongs to a suppressed domain (or is not an address at all).</summary>
    public bool IsSuppressed(string email)
    {
        var at = email.LastIndexOf('@');
        if (at < 0 || at == email.Length - 1)
            return true;

        var domain = email[(at + 1)..].Trim().ToLowerInvariant();
        return SuppressedDomains.Any(x => string.Equals(x.Trim(), domain, StringComparison.OrdinalIgnoreCase)
            || domain.EndsWith("." + x.Trim().TrimStart('.'), StringComparison.OrdinalIgnoreCase));
    }
}

/// <summary>SMTP submission settings; Amazon SES is the intended provider (<c>email-smtp.{region}.amazonaws.com</c>, port 587).</summary>
public class SmtpSettings
{
    public string Host { get; set; } = string.Empty;
    public int Port { get; set; } = 587;
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string FromAddress { get; set; } = string.Empty;
    public string FromName { get; set; } = "Timesheets";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(Host) && !string.IsNullOrWhiteSpace(FromAddress);
}

/// <summary>Twilio Messaging API settings. Give a messaging service SID or a from number.</summary>
public class TwilioSettings
{
    public string AccountSid { get; set; } = string.Empty;
    public string AuthToken { get; set; } = string.Empty;
    public string FromNumber { get; set; } = string.Empty;
    public string MessagingServiceSid { get; set; } = string.Empty;

    /// <summary>The public URL Twilio posts delivery status to (<c>/api/v1/integration/twilio/status</c>); also used to verify its signature.</summary>
    public string StatusCallbackUrl { get; set; } = string.Empty;

    /// <summary>The public URL Twilio posts received texts to (<c>/api/v1/integration/twilio/inbound</c>); also used to verify its signature.</summary>
    public string InboundUrl { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(AccountSid) && !string.IsNullOrWhiteSpace(AuthToken)
        && (!string.IsNullOrWhiteSpace(FromNumber) || !string.IsNullOrWhiteSpace(MessagingServiceSid));
}
