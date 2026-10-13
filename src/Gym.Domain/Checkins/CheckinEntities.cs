using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;

namespace Gym.Domain.Checkins;

[Table("Checkins")]
public class Checkin : TenantEntity
{
    public long MemberId { get; set; }
    public long? MemberCardId { get; set; }
    public string Method { get; set; } = "";
    public long? DeviceId { get; set; }
    public DateTime CheckinAt { get; set; }
    public DateTime? CheckoutAt { get; set; }
}

[Table("Devices")]
public class Device : TenantEntity
{
    public string Type { get; set; } = "";
    public string? Brand { get; set; }
    public string? Ip { get; set; }
    public int? Port { get; set; }
    public string? Config { get; set; }
    public string Status { get; set; } = Statuses.Active;
    public string? Secret { get; set; }
}

[Table("Lockers")]
public class Locker : TenantEntity
{
    public string No { get; set; } = "";
    public string Status { get; set; } = "idle";
}

[Table("LockerRentals")]
public class LockerRental : TenantEntity
{
    public long LockerId { get; set; }
    public long MemberId { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime? EndAt { get; set; }
}
