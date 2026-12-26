using System.Security.Cryptography;
using System.Text;

namespace Nullref.Timesheets.Infrastructure;

/// <summary>Checks the <c>Stripe-Signature</c> header of a webhook: <c>t=timestamp,v1=hex</c>, the v1 being HMAC-SHA256 of <c>"{t}.{body}"</c>.</summary>
public static class StripeSignature
{
    public const int ToleranceSeconds = 300;

    public static string Compute(string secret, long timestamp, string payload)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexStringLower(hmac.ComputeHash(Encoding.UTF8.GetBytes($"{timestamp}.{payload}")));
    }

    public static string Header(string secret, long timestamp, string payload) => $"t={timestamp},v1={Compute(secret, timestamp, payload)}";

    public static bool IsValid(string secret, string payload, string? header, DateTimeOffset now)
    {
        if (string.IsNullOrEmpty(secret) || string.IsNullOrEmpty(header))
            return false;

        long? timestamp = null;
        var signatures = new List<string>();
        foreach (var part in header.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            var pair = part.Split('=', 2);
            if (pair.Length != 2)
                continue;

            if (pair[0] == "t" && long.TryParse(pair[1], out var t))
                timestamp = t;
            else if (pair[0] == "v1")
                signatures.Add(pair[1]);
        }

        if (timestamp is null || signatures.Count == 0)
            return false;

        if (Math.Abs(now.ToUnixTimeSeconds() - timestamp.Value) > ToleranceSeconds)
            return false;

        var expected = Compute(secret, timestamp.Value, payload);
        return signatures.Any(x => SecureToken.HashEquals(expected, x));
    }
}
