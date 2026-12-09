using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Cards;
using Gym.Domain.Common;

namespace Gym.Domain.Members;

[Table("Members")]
public class Member : TenantEntity
{
    public string Name { get; set; } = "";
    public string PhoneEnc { get; set; } = "";
    public string PhoneHash { get; set; } = "";
    public int Gender { get; set; }
    public DateTime? Birthday { get; set; }
    public string? AvatarUrl { get; set; }
    public string? Source { get; set; }
    public long? OwnerSalesId { get; set; }
    public long? OwnerCoachId { get; set; }
    public string Status { get; set; } = Statuses.Active;
    public string? EmergencyContact { get; set; }
    public string? Remark { get; set; }
    public string? QrCode { get; set; }
    public string? WechatOpenId { get; set; }
    public List<MemberCard> Cards { get; set; } = new();
}

[Table("MemberTags")]
public class MemberTag : TenantEntity
{
    public string Name { get; set; } = "";
}

[Table("MemberTagLinks")]
public class MemberTagLink : TenantEntity
{
    public long MemberId { get; set; }
    public long TagId { get; set; }
}

[Table("BodyTests")]
public class BodyTest : TenantEntity
{
    public long MemberId { get; set; }
    public decimal? Height { get; set; }
    public decimal? Weight { get; set; }
    public decimal? BodyFat { get; set; }
    public decimal? MuscleMass { get; set; }
    public string? Data { get; set; }
    public string? Photos { get; set; }
    public DateTime TestAt { get; set; }
}

[Table("HealthDeclarations")]
public class HealthDeclaration : TenantEntity
{
    public long MemberId { get; set; }
    public string? Content { get; set; }
    public DateTime? SignedAt { get; set; }
}
