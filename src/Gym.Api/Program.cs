using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Gym.Shared;
using Gym.Api.Auth;
using Gym.Api.Hosting;
using Gym.Api.Http;
using Gym.Api.Hubs;
using Gym.Api.Tenancy;
using Gym.Application;
using Gym.Application.Abstractions;
using Gym.Infrastructure;
using Gym.Infrastructure.Adapters;
using Gym.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

var signingKey = builder.Configuration["Jwt:SigningKey"];
if (string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
    throw new InvalidOperationException("Jwt:SigningKey 至少需要 32 个字符。生产环境请用环境变量或服务器上的配置文件注入，不要写入仓库。");
if (string.IsNullOrWhiteSpace(builder.Configuration["Security:PhoneEncryptionKey"]))
    throw new InvalidOperationException("Security:PhoneEncryptionKey 未配置。");

builder.Host.UseSerilog((context, _, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .Enrich.FromLogContext()
    .WriteTo.Console());

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);
var smsConfigured = builder.Configuration["Sms:ExposeDebugCode"];
var exposeSmsCode = string.IsNullOrWhiteSpace(smsConfigured)
    ? builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing")
    : bool.TryParse(smsConfigured, out var smsParsed) && smsParsed;
builder.Services.AddSingleton<IStaffSmsOptions>(new StaffSmsOptions(
    exposeSmsCode,
    builder.Configuration.GetValue("Sms:MinIntervalSeconds", 60),
    builder.Configuration.GetValue("Sms:HourlyCap", 5)));
builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.Section));
builder.Services.AddSingleton<ITokenService, JwtTokenService>();
builder.Services.AddScoped<HttpTenantContext>();
builder.Services.AddScoped<ITenantContext>(sp => sp.GetRequiredService<HttpTenantContext>());
builder.Services.AddScoped<ICheckinNotifier, SignalRCheckinNotifier>();
builder.Services.AddScoped<IDeviceNotifier, SignalRDeviceNotifier>();
builder.Services.AddHealthChecks().AddDbContextCheck<GymDbContext>("database");
builder.Services.AddSignalR();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var jwt = builder.Configuration.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateIssuerSigningKey = true,
            ValidateLifetime = true,
            ValidIssuer = jwt.Issuer,
            ValidAudience = jwt.Audience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ClockSkew = TimeSpan.FromMinutes(1),
            RoleClaimType = System.Security.Claims.ClaimTypes.Role,
            NameClaimType = System.Security.Claims.ClaimTypes.NameIdentifier
        };
        options.Events = new JwtBearerEvents
        {
            OnChallenge = async context =>
            {
                context.HandleResponse();
                var expired = context.AuthenticateFailure is SecurityTokenExpiredException;
                await ApiResponses.WriteAsync(
                    context.HttpContext,
                    expired ? ErrorCodes.TokenExpired : ErrorCodes.Unauthorized,
                    expired ? "令牌过期" : "未登录或令牌无效");
            },
            OnForbidden = context => ApiResponses.WriteAsync(context.HttpContext, ErrorCodes.PermissionDenied, "无权限")
        };
    });

builder.Services.AddSingleton<IAuthorizationPolicyProvider, PermissionPolicyProvider>();
builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

var permit = builder.Configuration.GetValue("RateLimiting:PermitLimit", 120);
var authPermit = builder.Configuration.GetValue("RateLimiting:AuthPermitLimit", 10);
var windowSeconds = builder.Configuration.GetValue("RateLimiting:WindowSeconds", 60);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, _) =>
        await ApiResponses.WriteAsync(context.HttpContext, ErrorCodes.TooManyRequests, "请求过于频繁");
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(http =>
    {
        var key = http.User.Identity?.IsAuthenticated == true
            ? http.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "user"
            : http.Connection.RemoteIpAddress?.ToString() ?? "anon";
        return RateLimitPartition.GetFixedWindowLimiter("g:" + key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permit,
            Window = TimeSpan.FromSeconds(windowSeconds),
            QueueLimit = 0
        });
    });
    options.AddPolicy("auth", http => RateLimitPartition.GetFixedWindowLimiter(
        "a:" + (http.Connection.RemoteIpAddress?.ToString() ?? "anon"),
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = authPermit,
            Window = TimeSpan.FromSeconds(windowSeconds),
            QueueLimit = 0
        }));
});

builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
    .AllowAnyHeader()
    .AllowAnyMethod()
    .AllowCredentials()
    .SetIsOriginAllowed(_ => true)));

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
        JsonDefaults.Apply(options.JsonSerializerOptions);
    });
builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(pair => pair.Value?.Errors.Count > 0)
            .ToDictionary(pair => pair.Key, pair => pair.Value!.Errors.Select(error => error.ErrorMessage).ToArray());
        return new ObjectResult(ApiResponse<object>.Fail(ErrorCodes.ValidationFailed, "参数校验失败", context.HttpContext.TraceIdentifier, new { errors }))
        {
            StatusCode = StatusCodes.Status400BadRequest
        };
    };
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    foreach (var (name, title) in new (string, string)[]
    {
        ("admin", "管理后台 / 前台"),
        ("member", "会员小程序"),
        ("coach", "教练端"),
        ("platform", "平台运营"),
        ("device", "设备")
    })
    {
        options.SwaggerDoc(name, new OpenApiInfo { Title = $"Gym SaaS {title}", Version = "v1" });
    }

    options.DocInclusionPredicate((doc, api) => string.Equals(api.GroupName, doc, StringComparison.OrdinalIgnoreCase));
    options.MapType<long>(() => new OpenApiSchema { Type = "string", Format = "int64" });
    options.MapType<long?>(() => new OpenApiSchema { Type = "string", Format = "int64", Nullable = true });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header
    });
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
    options.OperationFilter<SwaggerHeaderFilter>();
});

var app = builder.Build();
await app.SeedDevelopmentDataAsync();

app.UseSerilogRequestLogging();
app.UseMiddleware<ExceptionHandlingMiddleware>();
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/admin/swagger.json", "admin");
        options.SwaggerEndpoint("/swagger/member/swagger.json", "member");
        options.SwaggerEndpoint("/swagger/coach/swagger.json", "coach");
        options.SwaggerEndpoint("/swagger/platform/swagger.json", "platform");
        options.SwaggerEndpoint("/swagger/device/swagger.json", "device");
    });
}

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseMiddleware<TenantContextMiddleware>();
app.UseMiddleware<DeviceSignatureMiddleware>();
app.UseAuthorization();
app.UseMiddleware<IdempotencyMiddleware>();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapHub<StoreHub>("/hubs/store");
app.MapHub<DeviceHub>("/hubs/device");
app.Run();

public partial class Program;
