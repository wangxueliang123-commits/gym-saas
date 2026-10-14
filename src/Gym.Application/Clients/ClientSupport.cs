using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Gym.Application.Abstractions;
using Gym.Domain.Members;
using Gym.Domain.Organizations;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Clients;

public static class EntryCodes
{
    public static string CacheKey(long tenantId, string code) => $"entry:{tenantId}:{code.Trim()}";

    public static string Create()
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        var bytes = RandomNumberGenerator.GetBytes(8);
        var chars = new char[8];
        for (var i = 0; i < chars.Length; i++)
            chars[i] = alphabet[bytes[i] % alphabet.Length];
        return "EC" + new string(chars);
    }
}

public static class ClientActors
{
    public const string Member = "member";
    public const string Staff = "staff";
    public const string StubSmsCode = "000000";

    public static void RequireMember(ITenantContext tenant)
    {
        if (!string.Equals(tenant.Actor, Member, StringComparison.Ordinal) || tenant.UserId <= 0)
            throw new BusinessException(ErrorCodes.PermissionDenied, "请使用会员登录");
    }

    public static async Task<Employee> RequireCoach(IGymDbContext db, ITenantContext tenant, CancellationToken cancellationToken)
    {
        if (string.Equals(tenant.Actor, Member, StringComparison.Ordinal))
            throw new BusinessException(ErrorCodes.PermissionDenied, "请使用员工登录");
        var employee = await db.Employees.FirstOrDefaultAsync(item => item.UserId == tenant.UserId, cancellationToken);
        if (employee is null || employee.Position is null || !employee.Position.Contains("教练", StringComparison.Ordinal))
            throw new BusinessException(ErrorCodes.PermissionDenied, "仅教练可访问");
        return employee;
    }
}

internal static class MemberAccounts
{
    public static string OpenId(string code)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim())));
        return "wx" + hash[..16].ToLowerInvariant();
    }

    public static bool IsPhone(string? phone) =>
        !string.IsNullOrWhiteSpace(phone) && Regex.IsMatch(phone, @"^1\d{10}$");

    public static string? ReadPhone(Member member, IPhoneProtector phones)
    {
        if (string.IsNullOrWhiteSpace(member.PhoneEnc))
            return null;
        try
        {
            var plain = phones.Decrypt(member.PhoneEnc);
            return IsPhone(plain) ? plain : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static async Task<Tenant> RequireTenant(IGymDbContext db, TimeProvider time, string tenantCode, CancellationToken cancellationToken)
    {
        var tenant = await db.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Code == tenantCode && !item.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Unauthorized, "租户或账号错误");
        if (tenant.Status != Statuses.Active)
            throw new BusinessException(ErrorCodes.FeatureNotEnabled, "租户已停用");
        if (tenant.ExpireAt is not null && tenant.ExpireAt < time.GetUtcNow().UtcDateTime)
            throw new BusinessException(ErrorCodes.FeatureNotEnabled, "租户套餐已到期");
        return tenant;
    }

    public static async Task<IReadOnlyList<long>> StoreIds(IGymDbContext db, long tenantId, long preferredStoreId, CancellationToken cancellationToken)
    {
        var ids = await db.Stores.IgnoreQueryFilters()
            .Where(item => item.TenantId == tenantId && !item.IsDeleted && item.Status == Statuses.Active)
            .Select(item => item.Id)
            .ToListAsync(cancellationToken);
        if (preferredStoreId > 0 && ids.Remove(preferredStoreId))
            ids.Insert(0, preferredStoreId);
        return ids;
    }
}
