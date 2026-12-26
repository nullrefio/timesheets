using System.Security.Cryptography;
using System.Text;

namespace Nullref.Timesheets.Infrastructure;

/// <summary>Checks the <c>X-Twilio-Signature</c> header on a webhook (HMAC-SHA1 of the URL plus the sorted form fields, base64).</summary>
public static class TwilioSignature
{
    public static string Compute(string authToken, string url, IEnumerable<KeyValuePair<string, string>> form)
    {
        var builder = new StringBuilder(url);
        foreach (var pair in form.OrderBy(x => x.Key, StringComparer.Ordinal))
            builder.Append(pair.Key).Append(pair.Value);

        using var hmac = new HMACSHA1(Encoding.UTF8.GetBytes(authToken));
        return Convert.ToBase64String(hmac.ComputeHash(Encoding.UTF8.GetBytes(builder.ToString())));
    }

    public static bool IsValid(string authToken, string url, IEnumerable<KeyValuePair<string, string>> form, string? signature)
    {
        if (string.IsNullOrEmpty(authToken) || string.IsNullOrEmpty(signature))
            return false;

        return SecureToken.HashEquals(Compute(authToken, url, form), signature);
    }
}
