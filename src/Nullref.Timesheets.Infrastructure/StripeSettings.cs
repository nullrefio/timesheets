namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>Stripe</c> section: card and ACH payment pages for issued invoices, and the webhook that reports the money arriving.
/// Without a secret key no payment page is made and invoices are paid by check, ACH or wire and recorded by hand.
/// </summary>
public class StripeSettings
{
    public const string DefaultBaseUrl = "https://api.stripe.com";

    /// <summary>Set it as <c>Stripe__SecretKey</c>; never commit a value.</summary>
    public string SecretKey { get; set; } = string.Empty;

    /// <summary>The signing secret of the webhook endpoint (<c>whsec_...</c>). Set it as <c>Stripe__WebhookSecret</c>.</summary>
    public string WebhookSecret { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = DefaultBaseUrl;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(SecretKey) && Uri.TryCreate(BaseUrl, UriKind.Absolute, out _);

    public bool WebhookConfigured => !string.IsNullOrWhiteSpace(WebhookSecret);
}
