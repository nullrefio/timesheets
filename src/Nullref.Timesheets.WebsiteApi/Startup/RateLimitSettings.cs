namespace Nullref.Timesheets.WebsiteApi.Startup;

/// <summary>Bound from the <c>RateLimit</c> section. Counts are requests per client address per minute.</summary>
public class RateLimitSettings
{
    public const string ApprovalLinkPolicy = "approval-link";
    public const string LoginPolicy = "login";
    public const string RecoveryPolicy = "recovery";
    public const string IntegrationPolicy = "integration";

    /// <summary>Every request, per client address.</summary>
    public int GlobalPerMinute { get; set; } = 600;

    /// <summary>The anonymous approval-link endpoints: a guess at a token is cheap, so keep this low.</summary>
    public int ApprovalLinkPerMinute { get; set; } = 20;

    /// <summary>The integration endpoint (one platform reporting placements, so higher than the anonymous links).</summary>
    public int IntegrationPerMinute { get; set; } = 120;

    /// <summary>Sign-in attempts.</summary>
    public int LoginPerMinute { get; set; } = 10;

    /// <summary>Invitations, password resets and sign-in links: asking for one, and trying a token.</summary>
    public int RecoveryPerMinute { get; set; } = 10;
}
