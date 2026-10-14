using System.Text.Json;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Rules;
using Gym.Domain.Sales;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Marketing;

public record CouponDto(long Id, string Name, string Type, decimal Value, decimal Threshold, DateTime? ValidFrom, DateTime? ValidTo, string Status, int Issued, int Unused);

public record CreateCouponCommand(string Name, string Type, decimal Value, decimal Threshold, DateTime? ValidFrom, DateTime? ValidTo) : IRequest<CouponDto>;

public record ListCouponsQuery : IRequest<IReadOnlyList<CouponDto>>;

public record IssueCouponCommand(long Id, List<long>? MemberIds, string? MemberStatus) : IRequest<IssueCouponResult>;

public record IssueCouponResult(int Issued);

public record MemberCouponDto(long Id, long CouponId, string Name, string Type, decimal Value, decimal Threshold, DateTime? ValidFrom, DateTime? ValidTo, string Status);

public record ListMemberCouponsQuery(long MemberId, string? Status) : IRequest<IReadOnlyList<MemberCouponDto>>;

public record CampaignDto(
    long Id,
    string Name,
    string Type,
    DateTime? StartAt,
    DateTime? EndAt,
    string Status,
    int? GroupSize,
    decimal? Price,
    int? ReferrerPoints,
    int? InviteePoints,
    long? InviteeCouponId);

public record CreateCampaignCommand(
    string Name,
    string Type,
    DateTime StartAt,
    DateTime EndAt,
    int? GroupSize,
    decimal? Price,
    int? ReferrerPoints,
    int? InviteePoints,
    long? InviteeCouponId) : IRequest<CampaignDto>;

public record ListCampaignsQuery : IRequest<IReadOnlyList<CampaignDto>>;

public record ChangeCampaignStatusCommand(long Id, string Status) : IRequest<CampaignDto>;

public record ClaimReferralCommand(long Id, long ReferrerId, long InviteeId) : IRequest<ReferralRewardDto>;

public record ReferralRewardDto(long CampaignId, int ReferrerBalance, int InviteeBalance, long? InviteeCouponId);

public record PointLedgerDto(long Id, long MemberId, string MemberName, int Change, string? Reason, int Balance, DateTime CreatedAt);

public record ListPointLedgersQuery(long? MemberId) : IRequest<IReadOnlyList<PointLedgerDto>>;

public record AdjustPointsCommand(long MemberId, int Change, string Reason) : IRequest<PointLedgerDto>;

public record MessageTemplateDto(long Id, string Name, string Channel, string Content, string Status);

public record CreateMessageTemplateCommand(string Name, string Channel, string Content) : IRequest<MessageTemplateDto>;

public record ListMessageTemplatesQuery : IRequest<IReadOnlyList<MessageTemplateDto>>;

public record MessageSendDto(long Id, long TemplateId, string TemplateName, long? MemberId, string? MemberName, string Channel, string? Target, string Status, string? ProviderRef, DateTime CreatedAt);

public record ListMessageSendsQuery : IRequest<IReadOnlyList<MessageSendDto>>;

public record BroadcastMessageCommand(long TemplateId, List<long> MemberIds) : IRequest<BroadcastMessageResult>;

public record BroadcastMessageResult(int Sent, int Failed);

public sealed class CreateCouponCommandValidator : AbstractValidator<CreateCouponCommand>
{
    public CreateCouponCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("优惠券名称不能为空");
        RuleFor(x => x.Type).Must(type => CouponTypes.All.Contains(type)).WithMessage("优惠券类型无效");
        RuleFor(x => x.Threshold).GreaterThanOrEqualTo(0).WithMessage("使用门槛不能为负");
        RuleFor(x => x.Value).GreaterThan(0).WithMessage("优惠力度必须大于 0");
        RuleFor(x => x.Value).LessThan(100).When(x => x.Type == CouponTypes.Discount).WithMessage("折扣百分比需小于 100");
        RuleFor(x => x.ValidTo).Must((command, end) => end is null || command.ValidFrom is null || end > command.ValidFrom).WithMessage("结束时间必须晚于开始时间");
    }
}

public sealed class IssueCouponCommandValidator : AbstractValidator<IssueCouponCommand>
{
    public IssueCouponCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.MemberIds).Must(ids => ids is null || ids.All(id => id > 0)).WithMessage("会员无效");
        RuleFor(x => x.MemberStatus).Must(status => string.IsNullOrWhiteSpace(status) || status is Statuses.Active or Statuses.Blacklist or Statuses.Disabled).WithMessage("会员状态无效");
    }
}

public sealed class ListMemberCouponsQueryValidator : AbstractValidator<ListMemberCouponsQuery>
{
    public ListMemberCouponsQueryValidator() => RuleFor(x => x.MemberId).GreaterThan(0).WithMessage("请选择会员");
}

public sealed class CreateCampaignCommandValidator : AbstractValidator<CreateCampaignCommand>
{
    public CreateCampaignCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("活动名称不能为空");
        RuleFor(x => x.Type).Must(type => CampaignTypes.All.Contains(type)).WithMessage("活动类型无效");
        RuleFor(x => x.StartAt).Must(value => value != default).WithMessage("请填写开始时间");
        RuleFor(x => x.EndAt).Must((command, end) => end > command.StartAt).WithMessage("结束时间必须晚于开始时间");
        RuleFor(x => x.GroupSize).GreaterThan(1).When(x => x.Type == CampaignTypes.Group).WithMessage("成团人数至少 2 人");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).When(x => x.Type is CampaignTypes.Group or CampaignTypes.Flash).WithMessage("活动价格不能为负");
        RuleFor(x => x.ReferrerPoints).GreaterThan(0).When(x => x.Type == CampaignTypes.Referral).WithMessage("推荐人积分必须大于 0");
        RuleFor(x => x.InviteePoints).GreaterThanOrEqualTo(0).When(x => x.Type == CampaignTypes.Referral).WithMessage("被推荐人积分不能为负");
    }
}

public sealed class ChangeCampaignStatusCommandValidator : AbstractValidator<ChangeCampaignStatusCommand>
{
    public ChangeCampaignStatusCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Status).Must(status => CampaignStatuses.Publish.Contains(status)).WithMessage("活动状态无效");
    }
}

public sealed class ClaimReferralCommandValidator : AbstractValidator<ClaimReferralCommand>
{
    public ClaimReferralCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.ReferrerId).GreaterThan(0).WithMessage("请选择推荐人");
        RuleFor(x => x.InviteeId).GreaterThan(0).WithMessage("请选择被推荐人");
        RuleFor(x => x.InviteeId).NotEqual(x => x.ReferrerId).WithMessage("不能转介绍自己");
    }
}

public sealed class AdjustPointsCommandValidator : AbstractValidator<AdjustPointsCommand>
{
    public AdjustPointsCommandValidator()
    {
        RuleFor(x => x.MemberId).GreaterThan(0).WithMessage("请选择会员");
        RuleFor(x => x.Change).NotEqual(0).WithMessage("积分变动不能为 0");
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(100).WithMessage("请填写原因");
    }
}

public sealed class CreateMessageTemplateCommandValidator : AbstractValidator<CreateMessageTemplateCommand>
{
    public CreateMessageTemplateCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("模板名称不能为空");
        RuleFor(x => x.Channel).Must(channel => MessageChannels.All.Contains(channel)).WithMessage("消息渠道无效");
        RuleFor(x => x.Content).NotEmpty().MaximumLength(500).WithMessage("消息内容不能为空");
    }
}

public sealed class BroadcastMessageCommandValidator : AbstractValidator<BroadcastMessageCommand>
{
    public BroadcastMessageCommandValidator()
    {
        RuleFor(x => x.TemplateId).GreaterThan(0).WithMessage("请选择消息模板");
        RuleFor(x => x.MemberIds).NotEmpty().WithMessage("请选择会员");
        RuleForEach(x => x.MemberIds).GreaterThan(0).WithMessage("会员无效");
    }
}

public sealed class ListCouponsHandler : IRequestHandler<ListCouponsQuery, IReadOnlyList<CouponDto>>
{
    private readonly IGymDbContext _db;
    public ListCouponsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<CouponDto>> Handle(ListCouponsQuery request, CancellationToken cancellationToken)
    {
        var coupons = await _db.Coupons.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        var held = await _db.MemberCoupons.AsNoTracking().Select(item => new { item.CouponId, item.Status }).ToListAsync(cancellationToken);
        return coupons.Select(item =>
        {
            var rows = held.Where(row => row.CouponId == item.Id).ToList();
            return MarketingMaps.Coupon(item, rows.Count, rows.Count(row => row.Status == CouponStatuses.Unused));
        }).ToList();
    }
}

public sealed class CreateCouponHandler : IRequestHandler<CreateCouponCommand, CouponDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public CreateCouponHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CouponDto> Handle(CreateCouponCommand request, CancellationToken cancellationToken)
    {
        var coupon = new Coupon
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = request.Name.Trim(),
            Type = request.Type,
            Value = FinanceRules.Round(request.Value),
            Threshold = FinanceRules.Round(request.Threshold),
            ValidFrom = request.ValidFrom is DateTime from ? MarketingMaps.AsUtc(from) : null,
            ValidTo = request.ValidTo is DateTime to ? MarketingMaps.AsUtc(to) : null,
            Status = Statuses.Active,
            CreatedBy = _tenant.UserId
        };
        _db.Coupons.Add(coupon);
        await _db.SaveChangesAsync(cancellationToken);
        return MarketingMaps.Coupon(coupon, 0, 0);
    }
}

public sealed class IssueCouponHandler : IRequestHandler<IssueCouponCommand, IssueCouponResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public IssueCouponHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<IssueCouponResult> Handle(IssueCouponCommand request, CancellationToken cancellationToken)
    {
        var coupon = await _db.Coupons.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "优惠券不存在");
        if (coupon.Status != Statuses.Active)
            throw new BusinessException(ErrorCodes.Conflict, "优惠券已停用");

        List<long> memberIds;
        if (request.MemberIds is { Count: > 0 })
        {
            memberIds = request.MemberIds.Distinct().ToList();
        }
        else if (!string.IsNullOrWhiteSpace(request.MemberStatus))
        {
            memberIds = await _db.Members.Where(item => item.Status == request.MemberStatus).OrderBy(item => item.Id).Select(item => item.Id).Take(201).ToListAsync(cancellationToken);
        }
        else
        {
            throw new BusinessException(ErrorCodes.ValidationFailed, "请选择会员");
        }

        if (memberIds.Count == 0)
            throw new BusinessException(ErrorCodes.ValidationFailed, "没有可发放的会员");
        if (memberIds.Count > 200)
            throw new BusinessException(ErrorCodes.ValidationFailed, "一次最多发放 200 张");

        var found = await _db.Members.Where(item => memberIds.Contains(item.Id)).Select(item => item.Id).ToListAsync(cancellationToken);
        if (found.Count != memberIds.Count)
            throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");

        var held = await _db.MemberCoupons.Where(item => item.CouponId == coupon.Id && memberIds.Contains(item.MemberId) && item.Status == CouponStatuses.Unused)
            .Select(item => item.MemberId)
            .ToListAsync(cancellationToken);
        if (held.Count > 0)
            throw new BusinessException(ErrorCodes.Conflict, "该会员已持有未使用的优惠券");

        foreach (var memberId in memberIds)
        {
            _db.MemberCoupons.Add(new MemberCoupon
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                CouponId = coupon.Id,
                MemberId = memberId,
                Status = CouponStatuses.Unused,
                CreatedBy = _tenant.UserId
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new IssueCouponResult(memberIds.Count);
    }
}

public sealed class ListMemberCouponsHandler : IRequestHandler<ListMemberCouponsQuery, IReadOnlyList<MemberCouponDto>>
{
    private readonly IGymDbContext _db;
    public ListMemberCouponsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<MemberCouponDto>> Handle(ListMemberCouponsQuery request, CancellationToken cancellationToken)
    {
        var query = _db.MemberCoupons.AsNoTracking().Where(item => item.MemberId == request.MemberId);
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(item => item.Status == request.Status);
        var rows = await query.OrderByDescending(item => item.CreatedAt).Take(100).ToListAsync(cancellationToken);
        var coupons = await _db.Coupons.AsNoTracking().Where(item => rows.Select(row => row.CouponId).Contains(item.Id)).ToDictionaryAsync(item => item.Id, cancellationToken);
        return rows.Select(item =>
        {
            coupons.TryGetValue(item.CouponId, out var coupon);
            return new MemberCouponDto(
                item.Id,
                item.CouponId,
                coupon?.Name ?? "",
                coupon?.Type ?? "",
                coupon?.Value ?? 0,
                coupon?.Threshold ?? 0,
                coupon?.ValidFrom,
                coupon?.ValidTo,
                item.Status);
        }).ToList();
    }
}

public sealed class ListCampaignsHandler : IRequestHandler<ListCampaignsQuery, IReadOnlyList<CampaignDto>>
{
    private readonly IGymDbContext _db;
    public ListCampaignsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<CampaignDto>> Handle(ListCampaignsQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.Campaigns.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(MarketingMaps.Campaign).ToList();
    }
}

public sealed class CreateCampaignHandler : IRequestHandler<CreateCampaignCommand, CampaignDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public CreateCampaignHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CampaignDto> Handle(CreateCampaignCommand request, CancellationToken cancellationToken)
    {
        if (request.Type == CampaignTypes.Referral && request.InviteeCouponId is long couponId
            && !await _db.Coupons.AnyAsync(item => item.Id == couponId && item.Status == Statuses.Active, cancellationToken))
            throw new BusinessException(ErrorCodes.NotFound, "优惠券不存在");

        var campaign = new Campaign
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = request.Name.Trim(),
            Type = request.Type,
            Rule = MarketingMaps.Rule(request),
            StartAt = MarketingMaps.AsUtc(request.StartAt),
            EndAt = MarketingMaps.AsUtc(request.EndAt),
            Status = CampaignStatuses.Draft,
            CreatedBy = _tenant.UserId
        };
        _db.Campaigns.Add(campaign);
        await _db.SaveChangesAsync(cancellationToken);
        return MarketingMaps.Campaign(campaign);
    }
}

public sealed class ChangeCampaignStatusHandler : IRequestHandler<ChangeCampaignStatusCommand, CampaignDto>
{
    private readonly IGymDbContext _db;
    public ChangeCampaignStatusHandler(IGymDbContext db) => _db = db;

    public async Task<CampaignDto> Handle(ChangeCampaignStatusCommand request, CancellationToken cancellationToken)
    {
        var campaign = await _db.Campaigns.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "活动不存在");
        campaign.Status = request.Status;
        await _db.SaveChangesAsync(cancellationToken);
        return MarketingMaps.Campaign(campaign);
    }
}

public sealed class ClaimReferralHandler : IRequestHandler<ClaimReferralCommand, ReferralRewardDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;
    public ClaimReferralHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<ReferralRewardDto> Handle(ClaimReferralCommand request, CancellationToken cancellationToken)
    {
        var campaign = await _db.Campaigns.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "活动不存在");
        if (campaign.Type != CampaignTypes.Referral)
            throw new BusinessException(ErrorCodes.ValidationFailed, "该活动不是转介绍");
        if (campaign.Status != CampaignStatuses.Online)
            throw new BusinessException(ErrorCodes.Conflict, "活动未上线");
        var now = _time.GetUtcNow().UtcDateTime;
        if (campaign.StartAt is DateTime start && start > now || campaign.EndAt is DateTime end && end <= now)
            throw new BusinessException(ErrorCodes.Conflict, "活动不在有效期内");

        var referrer = await _db.Members.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.ReferrerId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var invitee = await _db.Members.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.InviteeId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var marker = MarketingMaps.ReferralMarker(campaign.Id, invitee.Id);
        if (await _db.PointLedgers.AnyAsync(item => item.Reason == marker, cancellationToken))
            throw new BusinessException(ErrorCodes.Conflict, "该会员已被转介绍");

        var rule = MarketingMaps.ReadReferral(campaign.Rule);
        var referrerBalance = await PointBook.Add(_db, _tenant, referrer.Id, rule.ReferrerPoints, marker, cancellationToken);
        var inviteeBalance = rule.InviteePoints > 0
            ? await PointBook.Add(_db, _tenant, invitee.Id, rule.InviteePoints, "转介绍奖励", cancellationToken)
            : await PointBook.Balance(_db, invitee.Id, cancellationToken);
        if (rule.InviteeCouponId is long couponId)
        {
            var coupon = await _db.Coupons.FirstOrDefaultAsync(item => item.Id == couponId && item.Status == Statuses.Active, cancellationToken)
                ?? throw new BusinessException(ErrorCodes.NotFound, "优惠券不存在");
            var already = await _db.MemberCoupons.AnyAsync(item => item.CouponId == coupon.Id && item.MemberId == invitee.Id && item.Status == CouponStatuses.Unused, cancellationToken);
            if (!already)
            {
                _db.MemberCoupons.Add(new MemberCoupon
                {
                    TenantId = _tenant.TenantId,
                    StoreId = _tenant.StoreId,
                    CouponId = coupon.Id,
                    MemberId = invitee.Id,
                    Status = CouponStatuses.Unused,
                    CreatedBy = _tenant.UserId
                });
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new ReferralRewardDto(campaign.Id, referrerBalance, inviteeBalance, rule.InviteeCouponId);
    }
}

public sealed class ListPointLedgersHandler : IRequestHandler<ListPointLedgersQuery, IReadOnlyList<PointLedgerDto>>
{
    private readonly IGymDbContext _db;
    public ListPointLedgersHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<PointLedgerDto>> Handle(ListPointLedgersQuery request, CancellationToken cancellationToken)
    {
        var query = _db.PointLedgers.AsNoTracking().AsQueryable();
        if (request.MemberId is long memberId)
            query = query.Where(item => item.MemberId == memberId);
        var rows = await query.OrderByDescending(item => item.Id).Take(200).ToListAsync(cancellationToken);
        var names = await _db.Members.AsNoTracking().Where(item => rows.Select(row => row.MemberId).Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        return rows.Select(item => new PointLedgerDto(item.Id, item.MemberId, names.GetValueOrDefault(item.MemberId, ""), item.Change, item.Reason, item.Balance, item.CreatedAt)).ToList();
    }
}

public sealed class AdjustPointsHandler : IRequestHandler<AdjustPointsCommand, PointLedgerDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public AdjustPointsHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<PointLedgerDto> Handle(AdjustPointsCommand request, CancellationToken cancellationToken)
    {
        var member = await _db.Members.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.MemberId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var balance = await PointBook.Add(_db, _tenant, member.Id, request.Change, request.Reason.Trim(), cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);
        var row = await _db.PointLedgers.AsNoTracking().Where(item => item.MemberId == member.Id).OrderByDescending(item => item.Id).FirstAsync(cancellationToken);
        return new PointLedgerDto(row.Id, member.Id, member.Name, row.Change, row.Reason, balance, row.CreatedAt);
    }
}

public sealed class ListMessageTemplatesHandler : IRequestHandler<ListMessageTemplatesQuery, IReadOnlyList<MessageTemplateDto>>
{
    private readonly IGymDbContext _db;
    public ListMessageTemplatesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<MessageTemplateDto>> Handle(ListMessageTemplatesQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.MessageTemplates.AsNoTracking().OrderByDescending(item => item.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(item => new MessageTemplateDto(item.Id, item.Name, item.Channel, item.Content ?? "", item.Status)).ToList();
    }
}

public sealed class CreateMessageTemplateHandler : IRequestHandler<CreateMessageTemplateCommand, MessageTemplateDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    public CreateMessageTemplateHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<MessageTemplateDto> Handle(CreateMessageTemplateCommand request, CancellationToken cancellationToken)
    {
        var template = new MessageTemplate
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Name = request.Name.Trim(),
            Channel = request.Channel,
            Content = request.Content.Trim(),
            Status = Statuses.Active,
            CreatedBy = _tenant.UserId
        };
        _db.MessageTemplates.Add(template);
        await _db.SaveChangesAsync(cancellationToken);
        return new MessageTemplateDto(template.Id, template.Name, template.Channel, template.Content, template.Status);
    }
}

public sealed class ListMessageSendsHandler : IRequestHandler<ListMessageSendsQuery, IReadOnlyList<MessageSendDto>>
{
    private readonly IGymDbContext _db;
    public ListMessageSendsHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<MessageSendDto>> Handle(ListMessageSendsQuery request, CancellationToken cancellationToken)
    {
        var rows = await _db.MessageSends.AsNoTracking().OrderByDescending(item => item.Id).Take(200).ToListAsync(cancellationToken);
        var templates = await _db.MessageTemplates.AsNoTracking().Where(item => rows.Select(row => row.TemplateId).Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        var names = await _db.Members.AsNoTracking().Where(item => rows.Select(row => row.MemberId ?? 0).Contains(item.Id)).ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        return rows.Select(item => new MessageSendDto(
            item.Id,
            item.TemplateId,
            templates.GetValueOrDefault(item.TemplateId, ""),
            item.MemberId,
            item.MemberId is long memberId ? names.GetValueOrDefault(memberId) : null,
            item.Channel,
            item.Target,
            item.Status,
            item.ProviderRef,
            item.CreatedAt)).ToList();
    }
}

public sealed class BroadcastMessageHandler : IRequestHandler<BroadcastMessageCommand, BroadcastMessageResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    private readonly ISmsProvider _sms;
    private readonly IWeChatMessageProvider _wechat;
    public BroadcastMessageHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones, ISmsProvider sms, IWeChatMessageProvider wechat)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
        _sms = sms;
        _wechat = wechat;
    }

    public async Task<BroadcastMessageResult> Handle(BroadcastMessageCommand request, CancellationToken cancellationToken)
    {
        var template = await _db.MessageTemplates.FirstOrDefaultAsync(item => item.Id == request.TemplateId && item.Status == Statuses.Active, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "消息模板不存在");
        var memberIds = request.MemberIds.Distinct().ToList();
        if (memberIds.Count > 200)
            throw new BusinessException(ErrorCodes.ValidationFailed, "一次最多发送 200 人");
        var members = await _db.Members.Where(item => memberIds.Contains(item.Id)).ToListAsync(cancellationToken);
        if (members.Count != memberIds.Count)
            throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");

        var sent = 0;
        var failed = 0;
        foreach (var member in members)
        {
            string? target;
            string? providerRef = null;
            var status = MessageSendStatuses.Sent;
            if (template.Channel == MessageChannels.Sms)
            {
                var phone = string.IsNullOrWhiteSpace(member.PhoneEnc) ? "" : _phones.Decrypt(member.PhoneEnc);
                target = PhoneMask.Apply(phone);
                if (string.IsNullOrWhiteSpace(phone))
                {
                    status = MessageSendStatuses.Failed;
                }
                else
                {
                    providerRef = await _sms.SendAsync(phone, template.Content ?? "", cancellationToken);
                }
            }
            else
            {
                target = $"会员{member.Id}";
                providerRef = await _wechat.SendAsync(member.Id, template.Content ?? "", cancellationToken);
            }

            if (string.IsNullOrWhiteSpace(providerRef))
                status = MessageSendStatuses.Failed;
            if (status == MessageSendStatuses.Sent)
                sent++;
            else
                failed++;
            _db.MessageSends.Add(new MessageSend
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                TemplateId = template.Id,
                MemberId = member.Id,
                Channel = template.Channel,
                Target = target,
                Status = status,
                ProviderRef = providerRef,
                CreatedBy = _tenant.UserId
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new BroadcastMessageResult(sent, failed);
    }
}

internal static class PointBook
{
    public static async Task<int> Balance(IGymDbContext db, long memberId, CancellationToken cancellationToken) =>
        await db.PointLedgers.Where(item => item.MemberId == memberId).OrderByDescending(item => item.Id).Select(item => (int?)item.Balance).FirstOrDefaultAsync(cancellationToken) ?? 0;

    public static async Task<int> Add(IGymDbContext db, ITenantContext tenant, long memberId, int change, string reason, CancellationToken cancellationToken)
    {
        var balance = await Balance(db, memberId, cancellationToken);
        var next = balance + change;
        if (next < 0)
            throw new BusinessException(ErrorCodes.Conflict, "积分不足");
        db.PointLedgers.Add(new PointLedger
        {
            TenantId = tenant.TenantId,
            StoreId = tenant.StoreId,
            MemberId = memberId,
            Change = change,
            Reason = reason,
            Balance = next,
            CreatedBy = tenant.UserId
        });
        return next;
    }

    public static async Task AwardRetail(IGymDbContext db, ITenantContext tenant, long? memberId, string orderType, decimal paidAmount, CancellationToken cancellationToken)
    {
        if (orderType != "retail" || memberId is not long id)
            return;
        var points = MarketingRules.PointsForPayment(paidAmount);
        if (points <= 0)
            return;
        await Add(db, tenant, id, points, "消费", cancellationToken);
    }
}

internal static class CouponRedeem
{
    public static async Task<decimal> Apply(IGymDbContext db, long memberId, long memberCouponId, decimal amount, DateTime now, CancellationToken cancellationToken)
    {
        var held = await db.MemberCoupons.FirstOrDefaultAsync(item => item.Id == memberCouponId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "优惠券不存在");
        if (held.MemberId != memberId)
            throw new BusinessException(ErrorCodes.Conflict, "优惠券不属于该会员");
        if (held.Status != CouponStatuses.Unused)
            throw new BusinessException(ErrorCodes.Conflict, "优惠券已使用");
        var coupon = await db.Coupons.FirstOrDefaultAsync(item => item.Id == held.CouponId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "优惠券不存在");
        if (coupon.Status != Statuses.Active)
            throw new BusinessException(ErrorCodes.Conflict, "优惠券已停用");
        if (coupon.ValidFrom is DateTime from && from > now)
            throw new BusinessException(ErrorCodes.Conflict, "优惠券尚未生效");
        if (coupon.ValidTo is DateTime to && to < now)
            throw new BusinessException(ErrorCodes.Conflict, "优惠券已过期");
        var discount = MarketingRules.Discount(coupon.Type, coupon.Value, coupon.Threshold, amount);
        held.Status = CouponStatuses.Used;
        return discount;
    }
}

internal static class MarketingMaps
{
    public static CouponDto Coupon(Coupon coupon, int issued, int unused) => new(
        coupon.Id,
        coupon.Name,
        coupon.Type,
        coupon.Value,
        coupon.Threshold,
        coupon.ValidFrom,
        coupon.ValidTo,
        coupon.Status,
        issued,
        unused);

    public static string Rule(CreateCampaignCommand request) => request.Type switch
    {
        CampaignTypes.Group => JsonSerializer.Serialize(new { size = request.GroupSize, price = FinanceRules.Round(request.Price ?? 0) }, JsonDefaults.Options),
        CampaignTypes.Flash => JsonSerializer.Serialize(new { price = FinanceRules.Round(request.Price ?? 0) }, JsonDefaults.Options),
        _ => JsonSerializer.Serialize(new { referrerPoints = request.ReferrerPoints ?? 0, inviteePoints = request.InviteePoints ?? 0, inviteeCouponId = request.InviteeCouponId }, JsonDefaults.Options)
    };

    public static CampaignDto Campaign(Campaign campaign)
    {
        int? groupSize = null;
        decimal? price = null;
        int? referrerPoints = null;
        int? inviteePoints = null;
        long? inviteeCouponId = null;
        if (!string.IsNullOrWhiteSpace(campaign.Rule))
        {
            try
            {
                using var doc = JsonDocument.Parse(campaign.Rule);
                var root = doc.RootElement;
                if (root.TryGetProperty("size", out var size) && size.TryGetInt32(out var people))
                    groupSize = people;
                if (root.TryGetProperty("price", out var amount) && amount.TryGetDecimal(out var money))
                    price = money;
                if (root.TryGetProperty("referrerPoints", out var referrer) && referrer.TryGetInt32(out var referrerValue))
                    referrerPoints = referrerValue;
                if (root.TryGetProperty("inviteePoints", out var invitee) && invitee.TryGetInt32(out var inviteeValue))
                    inviteePoints = inviteeValue;
                if (root.TryGetProperty("inviteeCouponId", out var coupon) && coupon.ValueKind == JsonValueKind.String && long.TryParse(coupon.GetString(), out var couponId))
                    inviteeCouponId = couponId;
                else if (root.TryGetProperty("inviteeCouponId", out coupon) && coupon.ValueKind == JsonValueKind.Number && coupon.TryGetInt64(out couponId))
                    inviteeCouponId = couponId;
            }
            catch (JsonException)
            {
            }
        }

        return new CampaignDto(campaign.Id, campaign.Name, campaign.Type, campaign.StartAt, campaign.EndAt, campaign.Status, groupSize, price, referrerPoints, inviteePoints, inviteeCouponId);
    }

    public static ReferralRule ReadReferral(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new ReferralRule(0, 0, null);
        var dto = Campaign(new Campaign { Rule = json, Name = "", Type = CampaignTypes.Referral });
        return new ReferralRule(dto.ReferrerPoints ?? 0, dto.InviteePoints ?? 0, dto.InviteeCouponId);
    }

    public static string ReferralMarker(long campaignId, long inviteeId) => $"转介绍:{campaignId}:{inviteeId}";

    public static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}

internal sealed record ReferralRule(int ReferrerPoints, int InviteePoints, long? InviteeCouponId);
