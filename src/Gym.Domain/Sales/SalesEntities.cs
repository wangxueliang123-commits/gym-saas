using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;

namespace Gym.Domain.Sales;

[Table("Leads")]
public class Lead : TenantEntity
{
    public string Name { get; set; } = "";
    public string? Phone { get; set; }
    public string? Source { get; set; }
    public long? OwnerId { get; set; }
    public string Stage { get; set; } = "new";
    public DateTime? NextFollowAt { get; set; }
}

[Table("LeadFollowUps")]
public class LeadFollowUp : TenantEntity
{
    public long LeadId { get; set; }
    public string Content { get; set; } = "";
    public string? Method { get; set; }
    public DateTime FollowAt { get; set; }
}

[Table("Coupons")]
public class Coupon : TenantEntity
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public decimal Value { get; set; }
    public decimal Threshold { get; set; }
    public DateTime? ValidFrom { get; set; }
    public DateTime? ValidTo { get; set; }
    public string Status { get; set; } = Statuses.Active;
}

[Table("MemberCoupons")]
public class MemberCoupon : TenantEntity
{
    public long CouponId { get; set; }
    public long MemberId { get; set; }
    public string Status { get; set; } = "unused";
}

[Table("Campaigns")]
public class Campaign : TenantEntity
{
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string? Rule { get; set; }
    public DateTime? StartAt { get; set; }
    public DateTime? EndAt { get; set; }
    public string Status { get; set; } = "draft";
}

[Table("PointLedgers")]
public class PointLedger : TenantEntity
{
    public long MemberId { get; set; }
    public int Change { get; set; }
    public string? Reason { get; set; }
    public int Balance { get; set; }
}

[Table("MessageTemplates")]
public class MessageTemplate : TenantEntity
{
    public string Name { get; set; } = "";
    public string Channel { get; set; } = "";
    public string? Content { get; set; }
    public string Status { get; set; } = Statuses.Active;
}

[Table("MessageSends")]
public class MessageSend : TenantEntity
{
    public long TemplateId { get; set; }
    public long? MemberId { get; set; }
    public string Channel { get; set; } = "";
    public string? Target { get; set; }
    public string Status { get; set; } = MessageSendStatuses.Failed;
    public string? ProviderRef { get; set; }
}
