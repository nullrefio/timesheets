namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Bound from the <c>Integration</c> section: the shared key another platform (HireHub or another platform) sends in the
/// <c>X-Integration-Key</c> header to report a placement. Empty means the endpoint is off and answers 404.
/// </summary>
public class IntegrationSettings
{
    public const string HeaderName = "X-Integration-Key";

    /// <summary>At least 32 random characters. Set it as <c>Integration__ApiKey</c>; never commit a value.</summary>
    public string ApiKey { get; set; } = string.Empty;

    public bool IsEnabled => !string.IsNullOrWhiteSpace(ApiKey) && ApiKey.Length >= 32;
}
