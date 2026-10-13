using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;

namespace Gym.Domain.Staff;

[Table("CommissionRules")]
public class CommissionRule : TenantEntity
{
    public string Type { get; set; } = "";
    public string? Rule { get; set; }
    public DateTime? EffectiveFrom { get; set; }
}

[Table("Commissions")]
public class Commission : TenantEntity
{
    public long EmployeeId { get; set; }
    public string? SourceType { get; set; }
    public long? SourceId { get; set; }
    public decimal Amount { get; set; }
    public string Month { get; set; } = "";
}

[Table("Payrolls")]
public class Payroll : TenantEntity
{
    public long EmployeeId { get; set; }
    public string Month { get; set; } = "";
    public decimal Base { get; set; }
    [Column("Commission")]
    public decimal CommissionAmount { get; set; }
    public decimal Deduction { get; set; }
    public decimal Total { get; set; }
    public string Status { get; set; } = "draft";
}
