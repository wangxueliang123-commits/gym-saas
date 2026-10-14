using System.Security.Cryptography;
using System.Text;
using Gym.Application.Abstractions;
using Gym.Domain.Security;
using Gym.Infrastructure.Persistence;
using Gym.Shared;
using Microsoft.EntityFrameworkCore;

namespace Gym.Api.Http;

public sealed class IdempotencyMiddleware
{
    private readonly RequestDelegate _next;

    public IdempotencyMiddleware(RequestDelegate next) => _next = next;

    public async Task Invoke(HttpContext context, GymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        if (!RequiresKey(context.Request))
        {
            await _next(context);
            return;
        }

        if (!context.Request.Headers.TryGetValue("Idempotency-Key", out var keyValues) || string.IsNullOrWhiteSpace(keyValues))
        {
            await ApiResponses.WriteAsync(context, ErrorCodes.ValidationFailed, "Idempotency-Key 必填");
            return;
        }

        var key = keyValues.ToString();
        context.Request.EnableBuffering();
        string body;
        using (var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: false, leaveOpen: true))
        {
            body = await reader.ReadToEndAsync();
            context.Request.Body.Position = 0;
        }

        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{context.Request.Method}|{context.Request.Path}|{context.Request.QueryString}|{body}")));
        var now = time.GetUtcNow().UtcDateTime;
        var existing = await db.IdempotencyRecords.IgnoreQueryFilters()
            .FirstOrDefaultAsync(record => record.TenantId == tenant.TenantId && record.Key == key && !record.IsDeleted);

        if (existing is not null && existing.ExpiresAt > now)
        {
            if (!string.Equals(existing.RequestHash, hash, StringComparison.Ordinal))
            {
                await ApiResponses.WriteAsync(context, ErrorCodes.DuplicateSubmit, "重复提交");
                return;
            }

            context.Response.StatusCode = existing.StatusCode;
            context.Response.ContentType = existing.ResponseContentType ?? "application/json; charset=utf-8";
            await context.Response.WriteAsync(existing.ResponseBody);
            return;
        }

        var original = context.Response.Body;
        await using var buffer = new MemoryStream();
        context.Response.Body = buffer;
        try
        {
            await _next(context);
            buffer.Position = 0;
            var responseText = await new StreamReader(buffer).ReadToEndAsync();
            buffer.Position = 0;
            await buffer.CopyToAsync(original);

            if (context.Response.StatusCode is >= 200 and < 300)
            {
                db.IdempotencyRecords.Add(new IdempotencyRecord
                {
                    TenantId = tenant.TenantId,
                    StoreId = tenant.StoreId,
                    Key = key,
                    RequestHash = hash,
                    StatusCode = context.Response.StatusCode,
                    ResponseBody = responseText,
                    ResponseContentType = context.Response.ContentType,
                    ExpiresAt = now.AddHours(24),
                    CreatedBy = tenant.UserId
                });
                await db.SaveChangesAsync();
            }
        }
        finally
        {
            context.Response.Body = original;
        }
    }

    private static bool RequiresKey(HttpRequest request)
    {
        if (request.Method is not ("POST" or "PUT" or "PATCH"))
            return false;
        var path = request.Path.Value?.ToLowerInvariant() ?? "";
        if (path.Contains("/pay/notify") || path.Contains("/esign/notify"))
            return false;
        return path.Contains("/member-cards")
            || path.Contains("/orders")
            || path.Contains("/refund")
            || path.Contains("/pos/checkout")
            || path.Contains("/desk/");
    }
}
