using System.Security.Cryptography;
using System.Text;

namespace ReviewPilot.Api.Webhooks;

public static class WebhookSignature
{
    private const string shaPrefix = "sha256=";
    /// <summary>
    /// Returns true only if <paramref name="header"/> (X-Hub-Signature-256) is the
    /// HMAC-SHA256 of <paramref name="body"/> made with <paramref name="secret"/>.
    /// Returns false, and never throws, for a missing or malformed header.
    /// </summary>
    public static bool IsValid(byte[] body, string? header, string secret)
    {
        if (header == null || !header.StartsWith(shaPrefix, StringComparison.Ordinal)) return false;
        string hex = header[shaPrefix.Length..];

        byte[] received = [];
        try
        {
            received = Convert.FromHexString(hex);
        }
        catch (FormatException)
        {
            return false;
        }
        byte[] sec = Encoding.UTF8.GetBytes(secret);
        byte[] result = HMACSHA256.HashData(sec, body);
        return CryptographicOperations.FixedTimeEquals(result, received);

    }
}
