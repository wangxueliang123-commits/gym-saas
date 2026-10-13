namespace Gym.Shared;

public static class AppClock
{
    public static TimeZoneInfo China { get; } = ResolveChina();

    public static DateTime ToChina(DateTime utc)
    {
        var specified = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(specified, China);
    }

    public static DateTime ChinaToUtc(DateTime chinaLocal)
    {
        var unspecified = DateTime.SpecifyKind(chinaLocal, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, China);
    }

    private static TimeZoneInfo ResolveChina()
    {
        foreach (var id in new[] { "Asia/Shanghai", "China Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        return TimeZoneInfo.Utc;
    }
}
