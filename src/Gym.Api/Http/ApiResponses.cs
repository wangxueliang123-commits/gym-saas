using System.Text.Json;
using Gym.Shared;

namespace Gym.Api.Http;

public static class ApiResponses
{
    public static Task WriteAsync(HttpContext context, int code, string message, object? data = null)
    {
        context.Response.StatusCode = ErrorCodes.ToHttpStatus(code);
        context.Response.ContentType = "application/json; charset=utf-8";
        var body = ApiResponse<object>.Fail(code, message, context.TraceIdentifier, data);
        if (code == ErrorCodes.Ok)
            body = ApiResponse<object>.Success(data, context.TraceIdentifier);
        return context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonDefaults.Options));
    }
}
