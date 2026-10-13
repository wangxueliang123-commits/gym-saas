namespace Gym.Shared;

public static class PhoneMask
{
    public static string Apply(string? phone)
    {
        if (string.IsNullOrEmpty(phone) || phone.Length < 7)
            return "****";

        return string.Concat(phone.AsSpan(0, 3), "****", phone.AsSpan(phone.Length - 4));
    }
}
