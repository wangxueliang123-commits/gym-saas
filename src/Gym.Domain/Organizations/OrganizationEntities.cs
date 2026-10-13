using System.ComponentModel.DataAnnotations.Schema;
using Gym.Domain.Common;

namespace Gym.Domain.Organizations;

[Table("Tenants")]
public class Tenant : TenantEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string Plan { get; set; } = "";
    public DateTime? ExpireAt { get; set; }
    public string Status { get; set; } = Statuses.Active;
    public string? ContactPhone { get; set; }
    public int MaxStores { get; set; } = 1;
}

[Table("Stores")]
public class Store : TenantEntity
{
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? BusinessHours { get; set; }
    public string? Rules { get; set; }
    public string Status { get; set; } = Statuses.Active;
}

[Table("Users")]
public class User : TenantEntity
{
    public string UserName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string? Phone { get; set; }
    public string? DisplayName { get; set; }
    public string Status { get; set; } = Statuses.Active;
}

[Table("Roles")]
public class Role : TenantEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}

[Table("Permissions")]
public class Permission : BaseEntity
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}

[Table("UserRoles")]
public class UserRole : TenantEntity
{
    public long UserId { get; set; }
    public long RoleId { get; set; }
}

[Table("RolePermissions")]
public class RolePermission : TenantEntity
{
    public long RoleId { get; set; }
    public long PermissionId { get; set; }
}

[Table("Employees")]
public class Employee : TenantEntity
{
    public long UserId { get; set; }
    public string? Position { get; set; }
    public DateTime? HireDate { get; set; }
    public decimal BaseSalary { get; set; }
}
