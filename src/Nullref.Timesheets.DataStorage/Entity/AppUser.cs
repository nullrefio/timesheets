namespace Nullref.Timesheets.DataStorage.Entity;

/// <summary>
/// A sign-in account: agency staff, a clinician or a facility approver. The role decides the permissions (see RolePermissions); a clinician or approver row is linked to this account from the other side.
/// </summary>
public class AppUser : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Email = 254;
        public const int PasswordHash = 300;
        public const int DisplayName = 200;
        public const int PhoneE164 = 20;
        public const int SmsConsentText = 500;
        public const int SecurityStamp = 40;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>Sign-in name. Unique (case-insensitive by collation).</summary>
    [Required]
    [MaxLength(MaxLengthValues.Email)]
    [Indexed(name: "AppUserEmail", columnIndex: 0, isUnique: true)]
    public string Email { get; set; } = string.Empty;

    /// <summary>PBKDF2 hash, iterations.salt.hash. Never leaves the service layer. Empty while the account is invited and has not chosen a password.</summary>
    [Required(AllowEmptyStrings = true)]
    [MaxLength(MaxLengthValues.PasswordHash)]
    public string PasswordHash { get; set; } = string.Empty;

    [Required]
    [MaxLength(MaxLengthValues.DisplayName)]
    public string DisplayName { get; set; } = string.Empty;

    [Required]
    [EnumConstraint(typeof(UserRoleConstants))]
    public UserRoleConstants Role { get; set; } = UserRoleConstants.Unknown;

    /// <summary>Disabled, not deleted: everything the account touched stays attributed to it.</summary>
    [Required]
    [Indexed]
    public bool IsActive { get; set; } = true;

    public DateTime? LastLoginTimestamp { get; set; }

    /// <summary>The mobile number texts go to, in E.164 (<c>+12025550143</c>). Null until the person gives one.</summary>
    [MaxLength(MaxLengthValues.PhoneE164)]
    public string? PhoneE164 { get; set; }

    /// <summary>When the person agreed to receive texts. Texts are never sent without it.</summary>
    public DateTime? SmsOptInTimestamp { get; set; }

    /// <summary>The consent wording the person saw and agreed to, kept as shown.</summary>
    [MaxLength(MaxLengthValues.SmsConsentText)]
    public string? SmsConsentText { get; set; }

    /// <summary>
    /// Carried in every bearer token and compared on each request. Changing it signs the account out everywhere: it changes when the password
    /// is changed or reset, when the account is deactivated or reactivated, and when its role changes.
    /// </summary>
    [Required]
    [MaxLength(MaxLengthValues.SecurityStamp)]
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>Wrong passwords since the last good sign-in. Reaching the limit sets <see cref="LockedUntilTimestamp"/>.</summary>
    [Required]
    public int FailedLoginCount { get; set; }

    /// <summary>While in the future the account cannot sign in, whatever password is given.</summary>
    public DateTime? LockedUntilTimestamp { get; set; }

    // Navigation properties
    public virtual ICollection<FacilityApprover> FacilityApproverList { get; set; } = [];
}
