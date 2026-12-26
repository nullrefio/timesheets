namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>QuickBooks</c> section: the OAuth 2 app and the connected company. With no client id the API sync is off and the Invoices page
/// offers the import files instead. The refresh token rotates; the latest one is kept in the database and this value only seeds it.
/// </summary>
public class QuickBooksSettings
{
    public const string DefaultBaseUrl = "https://quickbooks.api.intuit.com";
    public const string DefaultTokenUrl = "https://oauth.platform.intuit.com/oauth2/v1/tokens/bearer";

    public string ClientId { get; set; } = string.Empty;

    /// <summary>Set it as <c>QuickBooks__ClientSecret</c>; never commit a value.</summary>
    public string ClientSecret { get; set; } = string.Empty;

    /// <summary>The company id (the realm) the app was authorised for.</summary>
    public string RealmId { get; set; } = string.Empty;

    /// <summary>The first refresh token, from authorising the app. Replaced in the database each time it is used.</summary>
    public string RefreshToken { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = DefaultBaseUrl;

    public string TokenUrl { get; set; } = DefaultTokenUrl;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(ClientId) && !string.IsNullOrWhiteSpace(ClientSecret) && !string.IsNullOrWhiteSpace(RealmId)
        && Uri.TryCreate(BaseUrl, UriKind.Absolute, out _) && Uri.TryCreate(TokenUrl, UriKind.Absolute, out _);
}
