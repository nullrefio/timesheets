namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// The rules a <b>new</b> password has to satisfy.
/// </summary>
/// <remarks>
/// Applied wherever a password is set or changed: accepting an invitation, the change-password and
/// the reset-password paths. Seeded demo accounts use a documented password that satisfies it.
/// </remarks>
public static class PasswordPolicy
{
    public const int MinimumLength = 10;
    public const int MaximumLength = 200;

    /// <summary>Shown to the user before they type, and echoed in the validation failure.</summary>
    public const string Description =
        "Passwords must be at least 10 characters and contain a letter and a number.";

    /// <summary>
    /// Returns null when <paramref name="password"/> is acceptable, or the reason it is not.
    /// </summary>
    /// <remarks>
    /// A maximum matters as much as a minimum: PBKDF2 hashes whatever it is handed, so an
    /// unbounded field is a cheap way to make every login attempt expensive.
    /// </remarks>
    public static string? Validate(string? password)
    {
        if (string.IsNullOrWhiteSpace(password))
            return "A password is required.";

        if (password.Length < MinimumLength)
            return $"Passwords must be at least {MinimumLength} characters.";

        if (password.Length > MaximumLength)
            return $"Passwords must be {MaximumLength} characters or fewer.";

        var hasLetter = false;
        var hasDigit = false;
        foreach (var character in password)
        {
            if (char.IsLetter(character)) hasLetter = true;
            else if (char.IsDigit(character)) hasDigit = true;
            if (hasLetter && hasDigit) return null;
        }

        return "Passwords must contain at least one letter and one number.";
    }

    public static bool IsValid(string? password) => Validate(password) is null;
}
