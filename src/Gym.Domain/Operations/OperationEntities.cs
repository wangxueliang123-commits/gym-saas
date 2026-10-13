using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;

namespace Gym.Domain.Operations;

[Table("Products")]
public class Product : TenantEntity
{
    public string Name { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
}

[Table("StockLedgers")]
public class StockLedger : TenantEntity
{
    public long ProductId { get; set; }
    public int Change { get; set; }
    public string Type { get; set; } = "";
}

[Table("Venues")]
public class Venue : TenantEntity
{
    public string Name { get; set; } = "";
    public string? PriceRule { get; set; }
}

[Table("VenueBookings")]
public class VenueBooking : TenantEntity
{
    public long VenueId { get; set; }
    public long? MemberId { get; set; }
    public DateTime StartAt { get; set; }
    public DateTime EndAt { get; set; }
    public string Status { get; set; } = "booked";
}

[Table("ContractTemplates")]
public class ContractTemplate : TenantEntity
{
    public string Name { get; set; } = "";
    public string? Content { get; set; }
    public string Status { get; set; } = Statuses.Active;
}

[Table("Contracts")]
public class Contract : TenantEntity
{
    public long MemberId { get; set; }
    public long? TemplateId { get; set; }
    public long? OrderId { get; set; }
    public string? FileUrl { get; set; }
    public DateTime? SignedAt { get; set; }
    public string Status { get; set; } = "draft";
}

[Table("AuditLogs")]
public class AuditLog : TenantEntity
{
    public long? UserId { get; set; }
    public string Action { get; set; } = "";
    public string Entity { get; set; } = "";
    public long? EntityId { get; set; }
    public string? Data { get; set; }
    public string? Ip { get; set; }
    public DateTime At { get; set; }
}
