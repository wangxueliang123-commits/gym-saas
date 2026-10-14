using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Members;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Clients;

public record MemberAuthDto(string AccessToken, int ExpiresIn, long MemberId, string Name, bool NeedBindPhone);

public record MemberWxLoginCommand(string TenantCode, string Code) : IRequest<MemberAuthDto>;

public record MemberPhoneLoginCommand(string TenantCode, string Phone, string Code) : IRequest<MemberAuthDto>;

public sealed class MemberWxLoginCommandValidator : AbstractValidator<MemberWxLoginCommand>
{
    public MemberWxLoginCommandValidator()
    {
        RuleFor(x => x.TenantCode).NotEmpty().MaximumLength(32).WithMessage("租户编码不能为空");
        RuleFor(x => x.Code).NotEmpty().Length(4, 128).WithMessage("微信登录码无效");
    }
}

public sealed class MemberPhoneLoginCommandValidator : AbstractValidator<MemberPhoneLoginCommand>
{
    public MemberPhoneLoginCommandValidator()
    {
        RuleFor(x => x.TenantCode).NotEmpty().MaximumLength(32).WithMessage("租户编码不能为空");
        RuleFor(x => x.Phone).Matches(@"^1\d{10}$").WithMessage("手机号格式不正确");
        RuleFor(x => x.Code).NotEmpty().WithMessage("验证码不能为空");
    }
}

public sealed class MemberWxLoginHandler : IRequestHandler<MemberWxLoginCommand, MemberAuthDto>
{
    private readonly IGymDbContext _db;
    private readonly IPhoneProtector _phones;
    private readonly ITokenService _tokens;
    private readonly TimeProvider _time;

    public MemberWxLoginHandler(IGymDbContext db, IPhoneProtector phones, ITokenService tokens, TimeProvider time)
    {
        _db = db;
        _phones = phones;
        _tokens = tokens;
        _time = time;
    }

    public async Task<MemberAuthDto> Handle(MemberWxLoginCommand request, CancellationToken cancellationToken)
    {
        var tenant = await MemberAccounts.RequireTenant(_db, _time, request.TenantCode.Trim(), cancellationToken);
        var openId = MemberAccounts.OpenId(request.Code);
        var member = await _db.Members.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.TenantId == tenant.Id && item.WechatOpenId == openId && !item.IsDeleted, cancellationToken);
        if (member is null)
        {
            var storeId = await _db.Stores.IgnoreQueryFilters()
                .Where(item => item.TenantId == tenant.Id && !item.IsDeleted)
                .OrderBy(item => item.Id)
                .Select(item => item.Id)
                .FirstOrDefaultAsync(cancellationToken);
            if (storeId == 0)
                throw new BusinessException(ErrorCodes.NotFound, "门店不存在");
            member = new Member
            {
                TenantId = tenant.Id,
                StoreId = storeId,
                Name = "微信用户",
                PhoneEnc = _phones.Encrypt(""),
                PhoneHash = _phones.Hash("openid:" + openId),
                WechatOpenId = openId,
                Status = Statuses.Active,
                Source = "wechat"
            };
            _db.Members.Add(member);
            await _db.SaveChangesAsync(cancellationToken);
            member.QrCode = $"MQR-{member.Id}";
            await _db.SaveChangesAsync(cancellationToken);
        }

        if (member.Status is Statuses.Blacklist or Statuses.Disabled)
            throw new BusinessException(ErrorCodes.Conflict, "会员状态不可登录");
        var stores = await MemberAccounts.StoreIds(_db, tenant.Id, member.StoreId, cancellationToken);
        var access = _tokens.CreateAccessToken(new TokenDescriptor(
            member.Id,
            member.Name,
            tenant.Id,
            ["member"],
            Array.Empty<string>(),
            stores,
            ClientActors.Member));
        return new MemberAuthDto(access.Token, access.ExpiresInSeconds, member.Id, member.Name, MemberAccounts.ReadPhone(member, _phones) is null);
    }
}

public sealed class MemberPhoneLoginHandler : IRequestHandler<MemberPhoneLoginCommand, MemberAuthDto>
{
    private readonly IGymDbContext _db;
    private readonly IPhoneProtector _phones;
    private readonly ITokenService _tokens;
    private readonly TimeProvider _time;

    public MemberPhoneLoginHandler(IGymDbContext db, IPhoneProtector phones, ITokenService tokens, TimeProvider time)
    {
        _db = db;
        _phones = phones;
        _tokens = tokens;
        _time = time;
    }

    public async Task<MemberAuthDto> Handle(MemberPhoneLoginCommand request, CancellationToken cancellationToken)
    {
        if (!string.Equals(request.Code.Trim(), ClientActors.StubSmsCode, StringComparison.Ordinal))
            throw new BusinessException(ErrorCodes.ValidationFailed, "验证码不正确");
        var tenant = await MemberAccounts.RequireTenant(_db, _time, request.TenantCode.Trim(), cancellationToken);
        var hash = _phones.Hash(request.Phone.Trim());
        var member = await _db.Members.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.TenantId == tenant.Id && item.PhoneHash == hash && !item.IsDeleted, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        if (member.Status is Statuses.Blacklist or Statuses.Disabled)
            throw new BusinessException(ErrorCodes.Conflict, "会员状态不可登录");
        var stores = await MemberAccounts.StoreIds(_db, tenant.Id, member.StoreId, cancellationToken);
        var access = _tokens.CreateAccessToken(new TokenDescriptor(
            member.Id,
            member.Name,
            tenant.Id,
            ["member"],
            Array.Empty<string>(),
            stores,
            ClientActors.Member));
        return new MemberAuthDto(access.Token, access.ExpiresInSeconds, member.Id, member.Name, MemberAccounts.ReadPhone(member, _phones) is null);
    }
}
