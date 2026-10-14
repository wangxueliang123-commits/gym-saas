using Gym.Application.Abstractions;
using Gym.Domain.Members;
using Gym.Domain.Organizations;
using Gym.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Gym.Infrastructure.Persistence;

public static class DevDataSeeder
{
    public static async Task SeedAsync(GymDbContext db, IPasswordHasher passwords, IConfiguration configuration, CancellationToken cancellationToken = default)
    {
        if (await db.Tenants.IgnoreQueryFilters().AnyAsync(t => t.Code == "fitpro" && !t.IsDeleted, cancellationToken))
            return;

        var password = configuration["Seed:AdminPassword"];
        if (string.IsNullOrWhiteSpace(password))
            password = "Passw0rd!";

        var now = DateTime.UtcNow;
        var permissions = PermissionCodes.All.Select(item => new Permission
        {
            Code = item.Code,
            Name = item.Name,
            CreatedAt = now
        }).ToList();
        db.Permissions.AddRange(permissions);
        await db.SaveChangesAsync(cancellationToken);

        var tenant = new Tenant
        {
            Code = "fitpro",
            Name = "FitPro 健身",
            Plan = "pro",
            Status = Statuses.Active,
            ExpireAt = now.AddYears(1),
            ContactPhone = "010-00000000",
            MaxStores = 5,
            CreatedAt = now
        };
        db.Tenants.Add(tenant);
        await db.SaveChangesAsync(cancellationToken);
        tenant.TenantId = tenant.Id;
        await db.SaveChangesAsync(cancellationToken);

        var store = new Store
        {
            TenantId = tenant.Id,
            Name = "旗舰店",
            Address = "示例路 1 号",
            Phone = "010-11111111",
            BusinessHours = "06:00-23:00",
            Status = Statuses.Active,
            CreatedAt = now
        };
        db.Stores.Add(store);
        await db.SaveChangesAsync(cancellationToken);
        store.StoreId = store.Id;
        await db.SaveChangesAsync(cancellationToken);

        var frontRole = new Role { TenantId = tenant.Id, Code = RoleCodes.FrontDesk, Name = "前台", CreatedAt = now };
        var coachRole = new Role { TenantId = tenant.Id, Code = RoleCodes.Coach, Name = "教练", CreatedAt = now };
        var viewRole = new Role { TenantId = tenant.Id, Code = RoleCodes.Viewer, Name = "只读", CreatedAt = now };
        db.Roles.AddRange(frontRole, coachRole, viewRole);
        await db.SaveChangesAsync(cancellationToken);

        foreach (var permission in permissions.Where(item => item.Code != PermissionCodes.MemberViewSensitive))
        {
            db.RolePermissions.Add(new RolePermission
            {
                TenantId = tenant.Id,
                RoleId = frontRole.Id,
                PermissionId = permission.Id,
                CreatedAt = now
            });
        }

        foreach (var code in CoachPermissionCodes)
        {
            db.RolePermissions.Add(new RolePermission
            {
                TenantId = tenant.Id,
                RoleId = coachRole.Id,
                PermissionId = permissions.Single(item => item.Code == code).Id,
                CreatedAt = now
            });
        }

        var viewPermission = permissions.Single(p => p.Code == PermissionCodes.MemberView);
        db.RolePermissions.Add(new RolePermission
        {
            TenantId = tenant.Id,
            RoleId = viewRole.Id,
            PermissionId = viewPermission.Id,
            CreatedAt = now
        });

        var frontUser = CreateUser(tenant.Id, store.Id, "frontdesk01", "前台小王", passwords.Hash(password), now);
        var viewUser = CreateUser(tenant.Id, store.Id, "viewer01", "只读账号", passwords.Hash(password), now);
        var coachUser = CreateUser(tenant.Id, store.Id, "coach01", "教练李明", passwords.Hash(password), now);
        db.Users.AddRange(frontUser, viewUser, coachUser);
        await db.SaveChangesAsync(cancellationToken);

        db.UserRoles.Add(new UserRole { TenantId = tenant.Id, UserId = frontUser.Id, RoleId = frontRole.Id, CreatedAt = now });
        db.UserRoles.Add(new UserRole { TenantId = tenant.Id, UserId = viewUser.Id, RoleId = viewRole.Id, CreatedAt = now });
        db.UserRoles.Add(new UserRole { TenantId = tenant.Id, UserId = coachUser.Id, RoleId = coachRole.Id, CreatedAt = now });
        db.Employees.Add(new Employee
        {
            TenantId = tenant.Id,
            StoreId = store.Id,
            UserId = frontUser.Id,
            Position = "前台",
            HireDate = now.Date,
            BaseSalary = 5000m,
            CreatedAt = now
        });
        db.Employees.Add(new Employee
        {
            TenantId = tenant.Id,
            StoreId = store.Id,
            UserId = viewUser.Id,
            Position = "店员",
            HireDate = now.Date,
            BaseSalary = 4000m,
            CreatedAt = now
        });
        db.Employees.Add(new Employee
        {
            TenantId = tenant.Id,
            StoreId = store.Id,
            UserId = coachUser.Id,
            Position = "教练",
            HireDate = now.Date,
            BaseSalary = 8000m,
            CreatedAt = now
        });
        db.MemberTags.Add(new MemberTag { TenantId = tenant.Id, StoreId = 0, Name = "高意向", CreatedAt = now });
        db.MemberTags.Add(new MemberTag { TenantId = tenant.Id, StoreId = 0, Name = "体验客户", CreatedAt = now });
        await db.SaveChangesAsync(cancellationToken);
    }

    private static readonly string[] CoachPermissionCodes =
    [
        PermissionCodes.MemberView,
        PermissionCodes.ClassView,
        PermissionCodes.ClassBook,
        PermissionCodes.PtView,
        PermissionCodes.PtBook,
        PermissionCodes.PtComplete,
        PermissionCodes.SalesView,
        PermissionCodes.SalesEdit,
        PermissionCodes.CommissionView
    ];

    private static User CreateUser(long tenantId, long storeId, string userName, string displayName, string passwordHash, DateTime now) => new()
    {
        TenantId = tenantId,
        StoreId = storeId,
        UserName = userName,
        DisplayName = displayName,
        PasswordHash = passwordHash,
        Status = Statuses.Active,
        CreatedAt = now
    };
}
