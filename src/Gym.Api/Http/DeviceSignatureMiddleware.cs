using Gym.Api.Tenancy;
using Gym.Infrastructure.Persistence;
using Gym.Shared;
using Microsoft.EntityFrameworkCore;

namespace Gym.Api.Http;

public sealed class DeviceSignatureMiddleware
{
    public const string DeviceIdItem = "Gym.DeviceId";
    private static readonly TimeSpan Skew = TimeSpan.FromMinutes(5);
    private readonly RequestDelegate _next;

    public DeviceSignatureMiddleware(RequestDelegate next) => _next = next;

    public async Task Invoke(HttpContext context, GymDbContext db, HttpTenantContext tenant, TimeProvider time)
    {
        var path = context.Request.Path.Value ?? "";
        if (!path.StartsWith("/api/v1/device", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        if (!long.TryParse(context.Request.Headers["X-Device-Id"], out var deviceId)
            || !long.TryParse(context.Request.Headers["X-Device-Timestamp"], out var unix)
            || string.IsNullOrWhiteSpace(context.Request.Headers["X-Device-Signature"]))
        {
            await ApiResponses.WriteAsync(context, ErrorCodes.Unauthorized, "设备签名无效");
            return;
        }

        var device = await db.Devices.IgnoreQueryFilters().FirstOrDefaultAsync(item => item.Id == deviceId && !item.IsDeleted);
        if (device is null || string.IsNullOrWhiteSpace(device.Secret) || device.Status == Statuses.Disabled)
        {
            await ApiResponses.WriteAsync(context, ErrorCodes.Unauthorized, "设备签名无效");
            return;
        }

        var now = new DateTimeOffset(time.GetUtcNow().UtcDateTime);
        var sent = DateTimeOffset.FromUnixTimeSeconds(unix);
        if ((now - sent).Duration() > Skew || !DeviceSignature.Matches(device.Secret, device.Id, unix, context.Request.Headers["X-Device-Signature"]))
        {
            await ApiResponses.WriteAsync(context, ErrorCodes.Unauthorized, (now - sent).Duration() > Skew ? "设备签名已过期" : "设备签名无效");
            return;
        }

        tenant.ApplyDevice(device.TenantId, device.StoreId);
        context.Items[DeviceIdItem] = device.Id;
        await _next(context);
    }
}
