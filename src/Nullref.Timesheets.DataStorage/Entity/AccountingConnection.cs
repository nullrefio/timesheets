namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// The OAuth refresh token for a connected accounting system. QuickBooks Online issues a new refresh token each time one is used, so the latest is kept
/// here; with no row the token from configuration is used. One row per provider.
/// </summary>
public class AccountingConnection : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Provider = 30;
        public const int RealmId = 50;
        public const int RefreshToken = 2000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>For example <c>QuickBooksOnline</c>. Unique.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Provider)]
    public string Provider { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.RealmId)]
    public string RealmId { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.RefreshToken)]
    public string RefreshToken { get; set; } = string.Empty;
}
