using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FluentValidation;
using Gym.Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Auth;

public record StaffSmsCodeResult(bool Sent, string? DebugCode);

public record SendStaffSmsCodeCommand(string TenantCode, string Phone) : IRequest<StaffSmsCodeResult>;

public record StaffSmsLoginCommand(string TenantCode, string Phone, string Code) : IRequest<LoginResultDto>;

public static class StaffSmsKeys
{
    public static string Lock(long tenantId, string phone) => $"sms:staff:lock:{tenantId}:{phone}";
    public static string Hour(long tenantId, string phone) => $"sms:staff:hour:{tenantId}:{phone}";
    public static string Code(long tenantId, string phone) => $"sms:staff:code:{tenantId}:{phone}";
}

public sealed class SendStaffSmsCodeCommandValidator : AbstractValidator<SendStaffSmsCodeCommand>
{
    public SendStaffSmsCodeCommandValidator()
    {
        RuleFor(x => x.TenantCode).NotEmpty().WithMessage("租户编码不能为空");
        RuleFor(x => x.Phone).Must(StaffSms.IsMobile).WithMessage("手机号格式不正确");
    }
}

public sealed class StaffSmsLoginCommandValidator : AbstractValidator<StaffSmsLoginCommand>
{
    public StaffSmsLoginCommandValidator()
    {
        RuleFor(x => x.TenantCode).NotEmpty().WithMessage("租户编码不能为空");
        RuleFor(x => x.Phone).Must(StaffSms.IsMobile).WithMessage("手机号格式不正确");
        RuleFor(x => x.Code).NotEmpty().Length(6).WithMessage("验证码不正确");
    }
}

public sealed class SendStaffSmsCodeHandler : IRequestHandler<SendStaffSmsCodeCommand, StaffSmsCodeResult>
{
    private readonly IGymDbContext _db;
    private readonly ICacheService _cache;
    private readonly ISmsProvider _sms;
    private readonly IStaffSmsOptions _options;
    private readonly TimeProvider _time;

    public SendStaffSmsCodeHandler(IGymDbContext db, ICacheService cache, ISmsProvider sms, IStaffSmsOptions options, TimeProvider time)
    {
        _db = db;
        _cache = cache;
        _sms = sms;
        _options = options;
        _time = time;
    }

    public async Task<StaffSmsCodeResult> Handle(SendStaffSmsCodeCommand request, CancellationToken cancellationToken)
    {
        var phone = request.Phone.Trim();
        var tenant = await _db.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Code == request.TenantCode.Trim() && !item.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Unauthorized, "租户或手机号不正确");
        if (tenant.Status != Statuses.Active)
            throw new BusinessException(ErrorCodes.FeatureNotEnabled, "租户已停用");
        if (tenant.ExpireAt is not null && tenant.ExpireAt < _time.GetUtcNow().UtcDateTime)
            throw new BusinessException(ErrorCodes.FeatureNotEnabled, "租户套餐已到期");

        var hourKey = StaffSmsKeys.Hour(tenant.Id, phone);
        var sent = await _cache.GetAsync<int>(hourKey, cancellationToken);
        if (sent >= _options.HourlyCap)
            throw new BusinessException(ErrorCodes.TooManyRequests, "验证码发送过于频繁");
        if (!await _cache.TryAcquireLockAsync(StaffSmsKeys.Lock(tenant.Id, phone), TimeSpan.FromSeconds(_options.MinIntervalSeconds), cancellationToken))
            throw new BusinessException(ErrorCodes.TooManyRequests, "验证码发送过于频繁");

        var user = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.TenantId == tenant.Id && item.Phone == phone && !item.IsDeleted, cancellationToken);
        if (user is null || user.Status != Statuses.Active)
            throw new BusinessException(ErrorCodes.ValidationFailed, "手机号未登记");

        await _cache.SetAsync(hourKey, sent + 1, TimeSpan.FromHours(1), cancellationToken);
        var code = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("000000");
        await _cache.SetAsync(StaffSmsKeys.Code(tenant.Id, phone), code, TimeSpan.FromMinutes(5), cancellationToken);
        await _sms.SendAsync(phone, $"验证码 {code}，5 分钟内有效", cancellationToken);
        return new StaffSmsCodeResult(true, _options.ExposeDebugCode ? code : null);
    }
}

public sealed class StaffSmsLoginHandler : IRequestHandler<StaffSmsLoginCommand, LoginResultDto>
{
    private readonly IGymDbContext _db;
    private readonly ICacheService _cache;
    private readonly ITokenService _tokens;
    private readonly TimeProvider _time;

    public StaffSmsLoginHandler(IGymDbContext db, ICacheService cache, ITokenService tokens, TimeProvider time)
    {
        _db = db;
        _cache = cache;
        _tokens = tokens;
        _time = time;
    }

    public async Task<LoginResultDto> Handle(StaffSmsLoginCommand request, CancellationToken cancellationToken)
    {
        var phone = request.Phone.Trim();
        var tenant = await _db.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Code == request.TenantCode.Trim() && !item.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Unauthorized, "租户或验证码不正确");
        var expected = await _cache.GetAsync<string>(StaffSmsKeys.Code(tenant.Id, phone), cancellationToken);
        if (string.IsNullOrWhiteSpace(expected) || !string.Equals(expected, request.Code.Trim(), StringComparison.Ordinal))
            throw new BusinessException(ErrorCodes.ValidationFailed, "验证码不正确");
        await _cache.RemoveAsync(StaffSmsKeys.Code(tenant.Id, phone), cancellationToken);

        var user = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.TenantId == tenant.Id && item.Phone == phone && !item.IsDeleted && item.Status == Statuses.Active, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Unauthorized, "租户或验证码不正确");
        return await AuthTokenFactory.IssueAsync(_db, _tokens, _time, user, tenant.Id, cancellationToken);
    }
}

internal static partial class StaffSms
{
    private static readonly Regex Mobile = new("^1[0-9]{10}$", RegexOptions.Compiled);
    public static bool IsMobile(string? phone) => phone is not null && Mobile.IsMatch(phone.Trim());
}
