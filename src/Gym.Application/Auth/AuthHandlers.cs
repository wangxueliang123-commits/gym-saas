using System.Security.Cryptography;
using System.Text;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Organizations;
using Gym.Domain.Security;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Auth;

public record LoginCommand(string TenantCode, string UserName, string Password) : IRequest<LoginResultDto>;

public record RefreshTokenCommand(string RefreshToken) : IRequest<LoginResultDto>;

public record LogoutCommand(string RefreshToken) : IRequest<Unit>;

public record GetCurrentUserQuery : IRequest<CurrentUserDto>;

public record LoginResultDto(string AccessToken, string RefreshToken, int ExpiresIn);

public record StoreBriefDto(long Id, string Name);

public record CurrentUserDto(
    long Id,
    string UserName,
    string? DisplayName,
    long TenantId,
    string TenantName,
    IReadOnlyList<string> Roles,
    IReadOnlyList<string> Permissions,
    IReadOnlyList<StoreBriefDto> Stores);

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.TenantCode).NotEmpty().WithMessage("租户编码不能为空");
        RuleFor(x => x.UserName).NotEmpty().WithMessage("用户名不能为空");
        RuleFor(x => x.Password).NotEmpty().WithMessage("密码不能为空");
    }
}

public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator() =>
        RuleFor(x => x.RefreshToken).NotEmpty().WithMessage("刷新令牌不能为空");
}

public sealed class LoginHandler : IRequestHandler<LoginCommand, LoginResultDto>
{
    private readonly IGymDbContext _db;
    private readonly IPasswordHasher _passwords;
    private readonly ITokenService _tokens;
    private readonly TimeProvider _time;

    public LoginHandler(IGymDbContext db, IPasswordHasher passwords, ITokenService tokens, TimeProvider time)
    {
        _db = db;
        _passwords = passwords;
        _tokens = tokens;
        _time = time;
    }

    public async Task<LoginResultDto> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var tenant = await _db.Tenants.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Code == request.TenantCode && !t.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Unauthorized, "租户或账号错误");

        if (tenant.Status != Statuses.Active)
            throw new BusinessException(ErrorCodes.FeatureNotEnabled, "租户已停用");
        if (tenant.ExpireAt is not null && tenant.ExpireAt < _time.GetUtcNow().UtcDateTime)
            throw new BusinessException(ErrorCodes.FeatureNotEnabled, "租户套餐已到期");

        var user = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.TenantId == tenant.Id && u.UserName == request.UserName && !u.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Unauthorized, "租户或账号错误");

        if (!_passwords.Verify(user.PasswordHash, request.Password))
            throw new BusinessException(ErrorCodes.Unauthorized, "租户或账号错误");
        if (user.Status != Statuses.Active)
            throw new BusinessException(ErrorCodes.StoreForbidden, "账号已停用");

        var access = await AuthTokenFactory.IssueAsync(_db, _tokens, _time, user, tenant.Id, cancellationToken);
        return access;
    }
}

public sealed class RefreshTokenHandler : IRequestHandler<RefreshTokenCommand, LoginResultDto>
{
    private readonly IGymDbContext _db;
    private readonly ITokenService _tokens;
    private readonly TimeProvider _time;

    public RefreshTokenHandler(IGymDbContext db, ITokenService tokens, TimeProvider time)
    {
        _db = db;
        _tokens = tokens;
        _time = time;
    }

    public async Task<LoginResultDto> Handle(RefreshTokenCommand request, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var hash = AuthTokenFactory.Hash(request.RefreshToken);
        var existing = await _db.RefreshTokens.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == hash && !t.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.TokenExpired, "令牌过期");

        if (existing.RevokedAt is not null || existing.ExpiresAt <= now)
            throw new BusinessException(ErrorCodes.TokenExpired, "令牌过期");

        var user = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == existing.UserId && !u.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Unauthorized, "未登录或令牌无效");
        if (user.Status != Statuses.Active)
            throw new BusinessException(ErrorCodes.StoreForbidden, "账号已停用");

        existing.RevokedAt = now;
        var issued = await AuthTokenFactory.IssueAsync(_db, _tokens, _time, user, user.TenantId, cancellationToken, existing);
        return issued;
    }
}

public sealed class LogoutHandler : IRequestHandler<LogoutCommand, Unit>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;

    public LogoutHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<Unit> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return Unit.Value;

        var hash = AuthTokenFactory.Hash(request.RefreshToken);
        var existing = await _db.RefreshTokens.IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.TokenHash == hash && !t.IsDeleted && t.RevokedAt == null, cancellationToken);
        if (existing is not null)
        {
            existing.RevokedAt = _time.GetUtcNow().UtcDateTime;
            await _db.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}

public sealed class GetCurrentUserHandler : IRequestHandler<GetCurrentUserQuery, CurrentUserDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public GetCurrentUserHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CurrentUserDto> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        var user = await _db.Users.IgnoreQueryFilters()
            .FirstOrDefaultAsync(u => u.Id == _tenant.UserId && !u.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Unauthorized, "未登录或令牌无效");
        var tenant = await _db.Tenants.IgnoreQueryFilters()
            .FirstAsync(t => t.Id == user.TenantId, cancellationToken);

        var roles = await (
            from ur in _db.UserRoles.IgnoreQueryFilters()
            join role in _db.Roles.IgnoreQueryFilters() on ur.RoleId equals role.Id
            where ur.UserId == user.Id && !ur.IsDeleted && !role.IsDeleted
            select role.Code).Distinct().ToListAsync(cancellationToken);

        var permissions = await (
            from ur in _db.UserRoles.IgnoreQueryFilters()
            join rp in _db.RolePermissions.IgnoreQueryFilters() on ur.RoleId equals rp.RoleId
            join p in _db.Permissions.IgnoreQueryFilters() on rp.PermissionId equals p.Id
            where ur.UserId == user.Id && !ur.IsDeleted && !rp.IsDeleted && !p.IsDeleted
            select p.Code).Distinct().ToListAsync(cancellationToken);

        var storeIds = _tenant.StoreIds.ToArray();
        var stores = await _db.Stores.IgnoreQueryFilters()
            .Where(s => storeIds.Contains(s.Id) && !s.IsDeleted)
            .Select(s => new StoreBriefDto(s.Id, s.Name))
            .ToListAsync(cancellationToken);

        return new CurrentUserDto(user.Id, user.UserName, user.DisplayName, tenant.Id, tenant.Name, roles, permissions, stores);
    }
}

internal static class AuthTokenFactory
{
    public const int RefreshDays = 14;

    public static async Task<LoginResultDto> IssueAsync(
        IGymDbContext db,
        ITokenService tokens,
        TimeProvider time,
        User user,
        long tenantId,
        CancellationToken cancellationToken,
        RefreshToken? previous = null)
    {
        var roles = await (
            from ur in db.UserRoles.IgnoreQueryFilters()
            join role in db.Roles.IgnoreQueryFilters() on ur.RoleId equals role.Id
            where ur.UserId == user.Id && !ur.IsDeleted && !role.IsDeleted
            select role.Code).Distinct().ToListAsync(cancellationToken);

        var permissions = await (
            from ur in db.UserRoles.IgnoreQueryFilters()
            join rp in db.RolePermissions.IgnoreQueryFilters() on ur.RoleId equals rp.RoleId
            join p in db.Permissions.IgnoreQueryFilters() on rp.PermissionId equals p.Id
            where ur.UserId == user.Id && !ur.IsDeleted && !rp.IsDeleted && !p.IsDeleted
            select p.Code).Distinct().ToListAsync(cancellationToken);

        List<long> storeIds;
        if (roles.Any(r => r is RoleCodes.Headquarters or RoleCodes.Boss or RoleCodes.Platform))
        {
            storeIds = await db.Stores.IgnoreQueryFilters()
                .Where(s => s.TenantId == tenantId && !s.IsDeleted)
                .Select(s => s.Id)
                .ToListAsync(cancellationToken);
        }
        else
        {
            storeIds = await db.Employees.IgnoreQueryFilters()
                .Where(e => e.UserId == user.Id && !e.IsDeleted && e.StoreId > 0)
                .Select(e => e.StoreId)
                .Distinct()
                .ToListAsync(cancellationToken);
            if (user.StoreId > 0 && !storeIds.Contains(user.StoreId))
                storeIds.Add(user.StoreId);
        }

        var access = tokens.CreateAccessToken(new TokenDescriptor(user.Id, user.UserName, tenantId, roles, permissions, storeIds));
        var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var hash = Hash(refresh);
        if (previous is not null)
            previous.ReplacedByHash = hash;

        db.RefreshTokens.Add(new RefreshToken
        {
            TenantId = tenantId,
            StoreId = storeIds.FirstOrDefault(),
            UserId = user.Id,
            TokenHash = hash,
            ExpiresAt = time.GetUtcNow().UtcDateTime.AddDays(RefreshDays),
            CreatedBy = user.Id
        });
        await db.SaveChangesAsync(cancellationToken);
        return new LoginResultDto(access.Token, refresh, access.ExpiresInSeconds);
    }

    public static string Hash(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
