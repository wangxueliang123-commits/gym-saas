using System.Security.Claims;
using Gym.Api.Auth;
using Gym.Application.Abstractions;
using Gym.Shared;

namespace Gym.Api.Tenancy;

public sealed class HttpTenantContext : ITenantContext
{
    public long TenantId { get; private set; }
    public long StoreId { get; private set; }
    public long UserId { get; private set; }
    public string Actor { get; private set; } = "staff";
    public bool BypassStoreFilter { get; private set; }
    public bool IsAuthenticated { get; private set; }
    public string? IpAddress { get; private set; }
    public IReadOnlyCollection<string> Permissions { get; private set; } = Array.Empty<string>();
    public IReadOnlyCollection<long> StoreIds { get; private set; } = Array.Empty<long>();

    public bool HasPermission(string permission) => Permissions.Contains(permission);

    public void Apply(ClaimsPrincipal user, HttpContext httpContext)
    {
        IpAddress = httpContext.Connection.RemoteIpAddress?.ToString();
        IsAuthenticated = user.Identity?.IsAuthenticated == true;
        if (!IsAuthenticated)
            return;

        UserId = ClaimsReader.LongClaim(user, ClaimTypes.NameIdentifier);
        TenantId = ClaimsReader.LongClaim(user, "tenant_id");
        Actor = user.FindFirst("actor")?.Value is { Length: > 0 } actor ? actor : "staff";
        Permissions = user.FindAll("permission").Select(claim => claim.Value).Distinct().ToArray();
        StoreIds = user.FindAll("store_id").Select(claim => long.TryParse(claim.Value, out var id) ? id : 0).Where(id => id > 0).Distinct().ToArray();
        BypassStoreFilter = user.FindAll(ClaimTypes.Role).Any(claim =>
            claim.Value is RoleCodes.Headquarters or RoleCodes.Boss or RoleCodes.Platform);
        StoreId = StoreIds.FirstOrDefault();

        if (!httpContext.Request.Headers.TryGetValue("X-Store-Id", out var raw)
            || !long.TryParse(raw, out var requested)
            || requested <= 0)
            return;

        if (!BypassStoreFilter && !StoreIds.Contains(requested))
            throw new BusinessException(ErrorCodes.StoreForbidden, "无该门店权限");

        StoreId = requested;
    }

    public void ApplyDevice(long tenantId, long storeId)
    {
        IsAuthenticated = true;
        TenantId = tenantId;
        StoreId = storeId;
        UserId = 0;
        Actor = "device";
        BypassStoreFilter = false;
        Permissions = Array.Empty<string>();
        StoreIds = [storeId];
    }
}
