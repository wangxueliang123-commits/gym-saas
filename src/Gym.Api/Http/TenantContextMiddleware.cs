using Gym.Api.Tenancy;

namespace Gym.Api.Http;

public sealed class TenantContextMiddleware
{
    private readonly RequestDelegate _next;

    public TenantContextMiddleware(RequestDelegate next) => _next = next;

    public async Task Invoke(HttpContext context, HttpTenantContext tenant)
    {
        tenant.Apply(context.User, context);
        await _next(context);
    }
}
