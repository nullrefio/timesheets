namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A one-time token for an account: an invitation, a password reset or a sign-in link. Only the token's hash is stored; it expires and works once.
/// </summary>
public class UserToken : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int TokenHash = 100;
        public const int ShortCode = 16;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "UserTokenUserPurpose", columnIndex: 0)]
    public Guid AppUserId { get; set; }

    [Required]
    [EnumConstraint(typeof(UserTokenPurposeConstants))]
    [Indexed(name: "UserTokenUserPurpose", columnIndex: 1)]
    public UserTokenPurposeConstants Purpose { get; set; } = UserTokenPurposeConstants.Unknown;

    /// <summary>SHA-256 of the token, base64. The token itself is never stored.</summary>
    [Required]
    [MaxLength(MaxLengthValues.TokenHash)]
    public string TokenHash { get; set; } = string.Empty;

    /// <summary>A short code standing for the same token, for a text message. It shares the token's expiry and single use.</summary>
    [MaxLength(MaxLengthValues.ShortCode)]
    public string? ShortCode { get; set; }

    /// <summary>When the token was made, by the application clock. Counts a person's recovery requests per hour.</summary>
    [Required]
    public DateTime IssuedTimestamp { get; set; }

    [Required]
    public DateTime ExpiresTimestamp { get; set; }

    public DateTime? UsedTimestamp { get; set; }

    // Navigation properties
    public virtual AppUser AppUser { get; set; }
}
