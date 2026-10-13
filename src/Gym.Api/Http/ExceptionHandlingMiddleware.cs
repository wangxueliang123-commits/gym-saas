using System.Diagnostics;
using FluentValidation;
using Gym.Shared;

namespace Gym.Api.Http;

public sealed class ExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<ExceptionHandlingMiddleware> _logger;
    private readonly IHostEnvironment _environment;

    public ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger, IHostEnvironment environment)
    {
        _next = next;
        _logger = logger;
        _environment = environment;
    }

    public async Task Invoke(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue("X-Request-Id", out var requestId) && !string.IsNullOrWhiteSpace(requestId))
            context.TraceIdentifier = requestId.ToString();

        try
        {
            await _next(context);
        }
        catch (BusinessException ex)
        {
            await ApiResponses.WriteAsync(context, ex.Code, ex.Message, ex.Details);
        }
        catch (ValidationException ex)
        {
            var errors = ex.Errors
                .GroupBy(error => ToCamel(error.PropertyName))
                .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).Distinct().ToArray());
            await ApiResponses.WriteAsync(context, ErrorCodes.ValidationFailed, "参数校验失败", new { errors });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unhandled exception {TraceId}", context.TraceIdentifier);
            WriteWindowsEvent(ex);
            var message = _environment.IsDevelopment() ? ex.Message : "服务器错误";
            await ApiResponses.WriteAsync(context, ErrorCodes.ServerError, message);
        }
    }

    private static string ToCamel(string name)
    {
        if (string.IsNullOrEmpty(name))
            return name;
        return char.ToLowerInvariant(name[0]) + name[1..];
    }

    private static void WriteWindowsEvent(Exception ex)
    {
        if (!OperatingSystem.IsWindows())
            return;
        try
        {
            EventLog.WriteEntry("Application", "GymSaaS " + ex.Message, EventLogEntryType.Error);
        }
        catch (Exception)
        {
        }
    }
}
