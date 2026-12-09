using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;

namespace Gym.Domain.Finance;

[Table("Orders")]
public class Order : TenantEntity
{
    public string OrderNo { get; set; } = "";
    public long? MemberId { get; set; }
    public string OrderType { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string Status { get; set; } = Statuses.Pending;
    public long? SalesId { get; set; }
    public string? Remark { get; set; }
    public long? MemberCouponId { get; set; }
    public List<OrderItem> Items { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
}

[Table("OrderItems")]
public class OrderItem : TenantEntity
{
    public long OrderId { get; set; }
    public Order? Order { get; set; }
    public string ItemType { get; set; } = "";
    public long? ItemId { get; set; }
    public int Qty { get; set; }
    public decimal Price { get; set; }
    public decimal Amount { get; set; }
}

[Table("Payments")]
public class Payment : TenantEntity
{
    public long OrderId { get; set; }
    public Order? Order { get; set; }
    public string Channel { get; set; } = "";
    public decimal Amount { get; set; }
    public string? TradeNo { get; set; }
    public DateTime? PaidAt { get; set; }
    public string Status { get; set; } = Statuses.Pending;
}

[Table("Refunds")]
public class Refund : TenantEntity
{
    public long OrderId { get; set; }
    public long? PaymentId { get; set; }
    public decimal Amount { get; set; }
    public string? Reason { get; set; }
    public string Status { get; set; } = Statuses.Pending;
}

[Table("RevenueRecognitions")]
public class RevenueRecognition : TenantEntity
{
    public long MemberCardId { get; set; }
    public string SourceType { get; set; } = "";
    public long? OrderId { get; set; }
    public decimal Amount { get; set; }
    public DateTime RecognizedAt { get; set; }
}

[Table("DailySettlements")]
public class DailySettlement : TenantEntity
{
    [Column("Date")]
    public DateTime BizDate { get; set; }
    public string? Summary { get; set; }
    public long? OperatorId { get; set; }
}

[Table("Invoices")]
public class Invoice : TenantEntity
{
    public long? OrderId { get; set; }
    public long? MemberId { get; set; }
    public string Title { get; set; } = "";
    public string? TaxNo { get; set; }
    public decimal Amount { get; set; }
    public string Kind { get; set; } = "personal";
    public string Status { get; set; } = InvoiceStatuses.Pending;
    public string? InvoiceNo { get; set; }
    public string? Remark { get; set; }
    public DateTime? IssuedAt { get; set; }
}

[Table("PaymentNotices")]
public class PaymentNotice : BaseEntity
{
    public string Channel { get; set; } = "";
    public string EventId { get; set; } = "";
    public string? OrderNo { get; set; }
    public string? TradeNo { get; set; }
    public bool Applied { get; set; }
    public string Message { get; set; } = "";
}
