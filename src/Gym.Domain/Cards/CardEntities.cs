using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;
using Gym.Domain.Members;

namespace Gym.Domain.Cards;

[Table("CardTypes")]
public class CardType : TenantEntity
{
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public decimal Price { get; set; }
    public int? Times { get; set; }
    public int ValidDays { get; set; }
    public string? StoreScope { get; set; }
    public string? TimeRule { get; set; }
    public int LeaveDays { get; set; }
    public string Status { get; set; } = Statuses.Active;
}

[Table("MemberCards")]
public class MemberCard : TenantEntity
{
    public long MemberId { get; set; }
    public Member? Member { get; set; }
    public long CardTypeId { get; set; }
    public CardType? CardType { get; set; }
    public string CardNo { get; set; } = "";
    public int? RemainTimes { get; set; }
    public decimal Balance { get; set; }
    public DateTime? StartAt { get; set; }
    public DateTime? EndAt { get; set; }
    public string Status { get; set; } = Statuses.Inactive;
    public string ActivateMode { get; set; } = ActivateModes.Immediate;
    public List<CardOperation> Operations { get; set; } = new();
}

[Table("CardOperations")]
public class CardOperation : TenantEntity
{
    public long MemberCardId { get; set; }
    public MemberCard? MemberCard { get; set; }
    public string OpType { get; set; } = "";
    public string? Before { get; set; }
    public string? After { get; set; }
    public decimal Amount { get; set; }
    public long? OperatorId { get; set; }
}

[Table("CardLeaves")]
public class CardLeave : TenantEntity
{
    public long MemberCardId { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public int Days { get; set; }
    public string Status { get; set; } = Statuses.Pending;
}
