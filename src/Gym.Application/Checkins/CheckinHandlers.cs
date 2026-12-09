using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Clients;
using Gym.Domain.Cards;
using Gym.Domain.Checkins;
using Gym.Domain.Finance;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Checkins;

public record CheckinCommand(string Method, string Credential, long? DeviceId) : IRequest<CheckinResultDto>;

public record CheckinResultDto(long CheckinId, string MemberName, string CardName, int? RemainTimes, DateTime? ExpireAt, bool OpenGate);

public record CheckoutCommand(long Id) : IRequest<CheckinListItemDto>;

public record CheckinListItemDto(long Id, long MemberId, long? MemberCardId, string Method, DateTime CheckinAt, DateTime? CheckoutAt);

public record ListCheckinsQuery(long? MemberId, int Page, int PageSize) : IRequest<PagedResult<CheckinListItemDto>>;

public record LiveCheckinStatsQuery : IRequest<LiveCheckinStatsDto>;

public record LiveCheckinStatsDto(int InGym);

public record ExitRecordDto(long Id, long MemberId, string MemberName, string Method, DateTime CheckinAt, DateTime CheckoutAt);

public record ListExitsQuery(int Page, int PageSize) : IRequest<PagedResult<ExitRecordDto>>;

public sealed class CheckinCommandValidator : AbstractValidator<CheckinCommand>
{
    public CheckinCommandValidator()
    {
        RuleFor(x => x.Method).Must(m => CheckinMethods.All.Contains(m)).WithMessage("签到方式无效");
        RuleFor(x => x.Credential).NotEmpty().WithMessage("凭证不能为空");
    }
}

public sealed class CheckinHandler : IRequestHandler<CheckinCommand, CheckinResultDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    private readonly ICheckinNotifier _notifier;
    private readonly IDeviceAdapter _devices;
    private readonly ICacheService _cache;
    private readonly TimeProvider _time;

    public CheckinHandler(
        IGymDbContext db,
        ITenantContext tenant,
        IPhoneProtector phones,
        ICheckinNotifier notifier,
        IDeviceAdapter devices,
        ICacheService cache,
        TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
        _notifier = notifier;
        _devices = devices;
        _cache = cache;
        _time = time;
    }

    public async Task<CheckinResultDto> Handle(CheckinCommand request, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var (member, preferredCard) = await FindMemberAsync(request, cancellationToken);
        if (member.Status == Statuses.Blacklist)
            throw new BusinessException(ErrorCodes.Conflict, "会员在黑名单中");
        if (member.Status == Statuses.Disabled)
            throw new BusinessException(ErrorCodes.Conflict, "会员已停用");
        var cards = preferredCard is null
            ? await _db.MemberCards.Include(c => c.CardType).Where(c => c.MemberId == member.Id).ToListAsync(cancellationToken)
            : new List<MemberCard> { preferredCard };

        var card = preferredCard ?? SelectCard(cards, now);
        if (card is null)
        {
            if (cards.Any(item => item.CardType?.Kind is CardKinds.Times or CardKinds.PersonalTraining && (item.RemainTimes ?? 0) <= 0))
                throw new BusinessException(ErrorCodes.InsufficientTimes, "剩余次数不足");
            throw new BusinessException(ErrorCodes.CardExpired, "没有可用的会籍卡");
        }
        var cardType = card.CardType ?? await _db.CardTypes.FirstAsync(t => t.Id == card.CardTypeId, cancellationToken);
        MembershipRules.EnsureCanCheckin(card, cardType, now);

        if (card.Status == Statuses.Inactive && card.ActivateMode == ActivateModes.FirstCheckin)
        {
            card.Status = Statuses.Active;
            card.StartAt = now;
            card.EndAt = cardType.ValidDays > 0 ? now.AddDays(cardType.ValidDays) : null;
        }

        if (cardType.Kind is CardKinds.Times or CardKinds.PersonalTraining)
        {
            card.RemainTimes = (card.RemainTimes ?? 0) - 1;
            if (card.RemainTimes <= 0)
            {
                card.RemainTimes = 0;
                card.Status = Statuses.Depleted;
            }

            if (cardType.Kind == CardKinds.Times && cardType.Times is > 0)
            {
                var amount = Math.Round(cardType.Price / cardType.Times.Value, 2, MidpointRounding.AwayFromZero);
                _db.RevenueRecognitions.Add(new RevenueRecognition
                {
                    TenantId = _tenant.TenantId,
                    StoreId = _tenant.StoreId,
                    MemberCardId = card.Id,
                    SourceType = "checkin",
                    Amount = amount,
                    RecognizedAt = now,
                    CreatedBy = _tenant.UserId
                });
            }
        }

        var checkin = new Checkin
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            MemberId = member.Id,
            MemberCardId = card.Id,
            Method = request.Method,
            DeviceId = request.DeviceId,
            CheckinAt = now,
            CreatedBy = _tenant.UserId
        };
        _db.Checkins.Add(checkin);
        await _db.SaveChangesAsync(cancellationToken);

        if (request.DeviceId is > 0)
            await _devices.OpenGateAsync(request.DeviceId.Value, cancellationToken);

        await _notifier.CheckinCreatedAsync(_tenant.StoreId, new CheckinNotice(checkin.Id, member.Id, member.Name, cardType.Name, now), cancellationToken);
        if (card.EndAt is not null && card.EndAt <= now.AddDays(7))
            await _notifier.CardExpiringAsync(_tenant.StoreId, new CardExpiringNotice(card.Id, member.Id, member.Name, card.EndAt), cancellationToken);

        return new CheckinResultDto(checkin.Id, member.Name, cardType.Name, card.RemainTimes, card.EndAt, true);
    }

    private async Task<(Domain.Members.Member Member, MemberCard? Card)> FindMemberAsync(CheckinCommand request, CancellationToken cancellationToken)
    {
        if (request.Method == CheckinMethods.Card)
        {
            var card = await _db.MemberCards.Include(c => c.CardType).Include(c => c.Member)
                .FirstOrDefaultAsync(c => c.CardNo == request.Credential, cancellationToken)
                ?? throw new BusinessException(ErrorCodes.MemberCardNotFound, "会员卡不存在");
            return (card.Member ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在"), card);
        }

        Domain.Members.Member? member = request.Method switch
        {
            CheckinMethods.Qrcode => await FindByEntryCode(request.Credential, cancellationToken),
            CheckinMethods.Manual => await _db.Members.FirstOrDefaultAsync(m => m.PhoneHash == _phones.Hash(request.Credential.Trim()), cancellationToken),
            CheckinMethods.Face when long.TryParse(request.Credential, out var id) => await _db.Members.FirstOrDefaultAsync(m => m.Id == id, cancellationToken),
            CheckinMethods.Face => await _db.Members.FirstOrDefaultAsync(m => m.QrCode == request.Credential, cancellationToken),
            _ => null
        };
        return (member ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在"), null);
    }

    private async Task<Domain.Members.Member?> FindByEntryCode(string credential, CancellationToken cancellationToken)
    {
        var memberId = await _cache.GetAsync<long>(EntryCodes.CacheKey(_tenant.TenantId, credential), cancellationToken);
        if (memberId > 0)
        {
            await _cache.RemoveAsync(EntryCodes.CacheKey(_tenant.TenantId, credential), cancellationToken);
            var matched = await _db.Members.FirstOrDefaultAsync(m => m.Id == memberId, cancellationToken);
            if (matched is not null)
                return matched;
        }

        return await _db.Members.FirstOrDefaultAsync(m => m.QrCode == credential, cancellationToken);
    }

    private static MemberCard? SelectCard(IEnumerable<MemberCard> cards, DateTime now)
    {
        var usable = cards.Where(c => c.CardType is not null).ToList();
        return usable.FirstOrDefault(c => c.Status == Statuses.Active && c.CardType!.Kind == CardKinds.Period && (c.EndAt is null || c.EndAt >= now))
            ?? usable.FirstOrDefault(c => c.Status == Statuses.Active && c.CardType!.Kind is CardKinds.Times or CardKinds.PersonalTraining && (c.RemainTimes ?? 0) > 0 && (c.EndAt is null || c.EndAt >= now))
            ?? usable.FirstOrDefault(c => c.Status == Statuses.Active && c.CardType!.Kind == CardKinds.StoredValue && (c.EndAt is null || c.EndAt >= now))
            ?? usable.FirstOrDefault(c => c.Status == Statuses.Inactive && c.ActivateMode == ActivateModes.FirstCheckin && (c.RemainTimes is null || c.RemainTimes > 0));
    }
}

public sealed class CheckoutHandler : IRequestHandler<CheckoutCommand, CheckinListItemDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;

    public CheckoutHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<CheckinListItemDto> Handle(CheckoutCommand request, CancellationToken cancellationToken)
    {
        var checkin = await _db.Checkins.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.CheckinNotFound, "签到记录不存在");
        checkin.CheckoutAt ??= _time.GetUtcNow().UtcDateTime;
        await _db.SaveChangesAsync(cancellationToken);
        return new CheckinListItemDto(checkin.Id, checkin.MemberId, checkin.MemberCardId, checkin.Method, checkin.CheckinAt, checkin.CheckoutAt);
    }
}

public sealed class ListCheckinsHandler : IRequestHandler<ListCheckinsQuery, PagedResult<CheckinListItemDto>>
{
    private readonly IGymDbContext _db;
    public ListCheckinsHandler(IGymDbContext db) => _db = db;

    public async Task<PagedResult<CheckinListItemDto>> Handle(ListCheckinsQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = Paging.Normalize(request.Page, request.PageSize);
        var query = _db.Checkins.AsNoTracking();
        if (request.MemberId is not null)
            query = query.Where(c => c.MemberId == request.MemberId);
        var total = await query.CountAsync(cancellationToken);
        var items = await query.OrderByDescending(c => c.CheckinAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new CheckinListItemDto(c.Id, c.MemberId, c.MemberCardId, c.Method, c.CheckinAt, c.CheckoutAt))
            .ToListAsync(cancellationToken);
        return new PagedResult<CheckinListItemDto> { Items = items, Total = total, Page = page, PageSize = pageSize };
    }
}

public sealed class LiveCheckinStatsHandler : IRequestHandler<LiveCheckinStatsQuery, LiveCheckinStatsDto>
{
    private readonly IGymDbContext _db;
    public LiveCheckinStatsHandler(IGymDbContext db) => _db = db;

    public async Task<LiveCheckinStatsDto> Handle(LiveCheckinStatsQuery request, CancellationToken cancellationToken)
    {
        var count = await _db.Checkins.CountAsync(c => c.CheckoutAt == null, cancellationToken);
        return new LiveCheckinStatsDto(count);
    }
}

public sealed class ListExitsHandler : IRequestHandler<ListExitsQuery, PagedResult<ExitRecordDto>>
{
    private readonly IGymDbContext _db;
    public ListExitsHandler(IGymDbContext db) => _db = db;

    public async Task<PagedResult<ExitRecordDto>> Handle(ListExitsQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = Paging.Normalize(request.Page, request.PageSize);
        var query = _db.Checkins.AsNoTracking().Where(item => item.CheckoutAt != null);
        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(item => item.CheckoutAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);
        var memberIds = rows.Select(item => item.MemberId).Distinct().ToList();
        var names = await _db.Members.AsNoTracking()
            .Where(item => memberIds.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
        return new PagedResult<ExitRecordDto>
        {
            Items = rows.Select(item => new ExitRecordDto(
                item.Id,
                item.MemberId,
                names.GetValueOrDefault(item.MemberId) ?? "",
                item.Method,
                item.CheckinAt,
                item.CheckoutAt!.Value)).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }
}
