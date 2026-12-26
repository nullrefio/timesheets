using System.Security.Cryptography;
using System.Text;

namespace Nullref.Timesheets.Infrastructure;

/// <summary>
/// Mints and digests the one-time tokens behind a password-reset link, an account invitation and
/// a facility approver's emailed single-timesheet approval link (PLAN.md D3).
/// </summary>
/// <remarks>
/// Two separate concerns live here on purpose. <see cref="Generate"/> produces the secret that goes
/// to the account owner and is never stored; <see cref="Hash"/> produces what
/// <c>ApprovalLink.TokenHash</c> keeps. A plain SHA-256 is correct for this where PBKDF2
/// (what <c>PasswordHasher</c> uses) would be wrong: the input is 256 bits of cryptographic
/// randomness rather than a human-chosen secret, so there is nothing for a work factor to protect
/// against, and the digest is computed on a request path where a deliberate hundred milliseconds
/// would buy nothing.
/// </remarks>
public static class SecureToken
{
    private const int TokenBytes = 32;

    /// <summary>
    /// A URL-safe token with 256 bits of entropy — safe to put in a link, and short enough to read
    /// out over the phone if it ever has to be.
    /// </summary>
    public static string Generate()
        => Base64UrlEncode(RandomNumberGenerator.GetBytes(TokenBytes));

    /// <summary>The storable digest of <paramref name="token"/>.</summary>
    public static string Hash(string token)
    {
        ArgumentException.ThrowIfNullOrEmpty(token);

        return Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    /// <summary>
    /// Constant-time comparison of two digests, so a caller cannot learn how much of a guessed
    /// token was correct from how long the comparison took.
    /// </summary>
    public static bool HashEquals(string? left, string? right)
    {
        if (string.IsNullOrEmpty(left) || string.IsNullOrEmpty(right)) return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(left),
            Encoding.UTF8.GetBytes(right));
    }

    /// <summary>Characters for a short code: no 0/O/1/I/L, so it survives being read out or typed from a text.</summary>
    private const string ShortCodeAlphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    /// <summary>
    /// A short single-use code (12 characters, about 59 bits) for a link that has to fit in a text message. It is weaker than
    /// <see cref="Generate"/>, so it only ever stands for a token that is also single use, expires, and is rate limited.
    /// </summary>
    public static string GenerateShortCode()
        => string.Create(12, 0, static (span, _) =>
        {
            for (var i = 0; i < span.Length; i++)
                span[i] = ShortCodeAlphabet[RandomNumberGenerator.GetInt32(ShortCodeAlphabet.Length)];
        });

    private static string Base64UrlEncode(byte[] value)
        => Convert.ToBase64String(value)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
}
