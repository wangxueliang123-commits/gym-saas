namespace Gym.Domain.Rules;

public static class ClassRules
{
    public static readonly TimeSpan CancelLead = TimeSpan.FromHours(2);
    public static readonly TimeSpan CheckinLead = TimeSpan.FromMinutes(30);

    public const string Scheduled = "scheduled";
    public const string Cancelled = "cancelled";
    public const string Booked = "booked";
    public const string Waitlist = "waitlist";
    public const string CheckedIn = "checked_in";
    public const string NoShow = "noshow";
    public const string Completed = "completed";

    public static bool IsLateCancel(DateTime startUtc, DateTime nowUtc) =>
        nowUtc > startUtc - CancelLead;

    public static bool CanCheckin(DateTime startUtc, DateTime endUtc, DateTime nowUtc) =>
        nowUtc >= startUtc - CheckinLead && nowUtc <= endUtc;

    public static bool OccupiesSeat(string status) =>
        status is Booked or CheckedIn;

    public static bool BlocksDuplicate(string status) =>
        status is Booked or Waitlist or CheckedIn;

    public static string NextBookingStatus(int capacity, int occupied)
    {
        if (capacity <= 0)
            throw new BusinessException(ErrorCodes.ClassFull, "课程不可预约");
        return occupied >= capacity ? Waitlist : Booked;
    }

    public static decimal UnitAmount(decimal price, int? times)
    {
        if (times is not > 0 || price <= 0)
            return 0;
        return Math.Round(price / times.Value, 2, MidpointRounding.AwayFromZero);
    }
}
