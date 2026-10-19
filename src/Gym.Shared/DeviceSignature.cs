using System.Security.Cryptography;
using System.Text;

namespace Gym.Shared;

public static class DeviceSignature
{
    public static string Sign(string secret, long deviceId, long unixSeconds)
    {
        var hash = HMACSHA256.HashData(
            Encoding.UTF8.GetBytes(secret),
            Encoding.UTF8.GetBytes($"{deviceId}.{unixSeconds}"));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    public static bool Matches(string secret, long deviceId, long unixSeconds, string? signature)
    {
        if (string.IsNullOrWhiteSpace(signature))
            return false;
        var expected = Encoding.UTF8.GetBytes(Sign(secret, deviceId, unixSeconds));
        var actual = Encoding.UTF8.GetBytes(signature.Trim().ToLowerInvariant());
        return expected.Length == actual.Length && CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
