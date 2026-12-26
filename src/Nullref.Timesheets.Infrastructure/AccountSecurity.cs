namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// The fixed rules for account access (next-phase plan, step 29). They are policy rather than deployment settings, so they live in code
/// where a test can pin them.
/// </summary>
public static class AccountSecurity
{
    /// <summary>An invitation works for this many days.</summary>
    public const int InviteDays = 7;

    /// <summary>A password-reset link works for this many minutes.</summary>
    public const int PasswordResetMinutes = 60;

    /// <summary>A sign-in link works for this many minutes.</summary>
    public const int SignInLinkMinutes = 15;

    /// <summary>This many wrong passwords in a row lock the account.</summary>
    public const int MaxFailedLogins = 5;

    /// <summary>How long a locked account stays locked.</summary>
    public const int LockoutMinutes = 15;

    /// <summary>At most this many reset or sign-in messages are made for one account in an hour; further requests are quietly ignored.</summary>
    public const int MaxRecoveryRequestsPerHour = 3;

    /// <summary>Roles that may use an emailed sign-in link instead of a password.</summary>
    public static bool AllowsSignInLink(UserRoleConstants role) => role is UserRoleConstants.Clinician or UserRoleConstants.Approver;
}
