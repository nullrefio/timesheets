namespace Nullref.Timesheets.Domain.Types;

/// <summary>
/// What a one-time account token is for. Stored as its underlying <c>int</c>, so the numeric values are contractual: append new
/// members, never renumber or reuse.
/// </summary>
public enum UserTokenPurposeConstants
{
    [Display(Name = "Unknown")]
    Unknown = 0,

    [Display(Name = "Invite")]
    [Description("Lets a new account set its first password.")]
    Invite = 1,

    [Display(Name = "PasswordReset")]
    [Description("Lets a person choose a new password.")]
    PasswordReset = 2,

    [Display(Name = "SignInLink")]
    [Description("Signs a clinician or approver in once, without a password.")]
    SignInLink = 3,
}
