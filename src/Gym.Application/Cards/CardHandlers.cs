using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Cards;
using Gym.Domain.Classes;
using Gym.Domain.Events;
using Gym.Domain.Finance;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Cards;

public record CardTypeDto(
    long Id,
    string Name,
    string Kind,
    decimal Price,
    int? Times,
    int ValidDays,
    string? StoreScope,
    string? TimeRule,
    int LeaveDays,
    string Status,
    DateTime CreatedAt);

public record CreateCardTypeCommand(
    string Name,
    string Kind,
    decimal Price,
    int? Times,
    int ValidDays,
    string? StoreScope,
    string? TimeRule,
    int LeaveDays,
    bool SharedAcrossStores) : IRequest<CardTypeDto>;

public record UpdateCardTypeCommand(
    long Id,
    string Name,
    string Kind,
    decimal Price,
    int? Times,
    int ValidDays,
    string? StoreScope,
    string? TimeRule,
    int LeaveDays,
    bool SharedAcrossStores) : IRequest<CardTypeDto>;

public record ChangeCardTypeStatusCommand(long Id, string Status) : IRequest<CardTypeDto>;

public record ListCardTypesQuery : IRequest<IReadOnlyList<CardTypeDto>>;

public record PaymentInput(string Channel, decimal Amount);

public record OpenMemberCardCommand(
    long MemberId,
    long CardTypeId,
    string ActivateMode,
    long? SalesId,
    long? CouponId,
    List<PaymentInput> Payments) : IRequest<OpenMemberCardResult>;

public record OpenMemberCardResult(long OrderId, long MemberCardId, string PayStatus);

public record MemberCardDto(
    long Id,
    long MemberId,
    long CardTypeId,
    string? CardTypeName,
    string CardNo,
    string? Kind,
    int? RemainTimes,
    decimal Balance,
    DateTime? StartAt,
    DateTime? EndAt,
    string Status,
    string ActivateMode);

public record CardOperationDto(long Id, string OpType, decimal Amount, string? Before, string? After, DateTime CreatedAt, long? OperatorId);

public record MemberCardDetailDto(MemberCardDto Card, IReadOnlyList<CardOperationDto> Operations);

public record ListMemberCardsQuery(long? MemberId, string? Status, bool ExpiringSoon) : IRequest<IReadOnlyList<MemberCardDto>>;

public record GetMemberCardQuery(long Id) : IRequest<MemberCardDetailDto>;

public sealed class CreateCardTypeCommandValidator : AbstractValidator<CreateCardTypeCommand>
{
    public CreateCardTypeCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("卡种名称不能为空");
        RuleFor(x => x.Kind).Must(k => CardKinds.All.Contains(k)).WithMessage("卡种类型无效");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("售价不能为负");
        RuleFor(x => x.ValidDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Times)
            .Must((cmd, times) => cmd.Kind is not (CardKinds.Times or CardKinds.PersonalTraining) || times is > 0)
            .WithMessage("次卡和私教课包必须填写次数");
    }
}

public sealed class UpdateCardTypeCommandValidator : AbstractValidator<UpdateCardTypeCommand>
{
    public UpdateCardTypeCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(50).WithMessage("卡种名称不能为空");
        RuleFor(x => x.Kind).Must(k => CardKinds.All.Contains(k)).WithMessage("卡种类型无效");
        RuleFor(x => x.Price).GreaterThanOrEqualTo(0).WithMessage("售价不能为负");
        RuleFor(x => x.ValidDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.Times)
            .Must((cmd, times) => cmd.Kind is not (CardKinds.Times or CardKinds.PersonalTraining) || times is > 0)
            .WithMessage("次卡和私教课包必须填写次数");
    }
}

public sealed class OpenMemberCardCommandValidator : AbstractValidator<OpenMemberCardCommand>
{
    public OpenMemberCardCommandValidator()
    {
        RuleFor(x => x.MemberId).GreaterThan(0);
        RuleFor(x => x.CardTypeId).GreaterThan(0);
        RuleFor(x => x.ActivateMode).Must(m => ActivateModes.All.Contains(m)).WithMessage("开卡方式无效");
        RuleFor(x => x.CouponId).GreaterThan(0).When(x => x.CouponId is not null);
        RuleFor(x => x.Payments).NotEmpty().When(x => x.CouponId is null).WithMessage("请填写支付明细");
        RuleForEach(x => x.Payments).ChildRules(p =>
        {
            p.RuleFor(x => x.Channel).Must(c => PayChannels.All.Contains(c)).WithMessage("支付渠道无效");
            p.RuleFor(x => x.Amount).GreaterThan(0).WithMessage("支付金额必须大于 0");
        });
    }
}

public sealed class ListCardTypesHandler : IRequestHandler<ListCardTypesQuery, IReadOnlyList<CardTypeDto>>
{
    private readonly IGymDbContext _db;
    public ListCardTypesHandler(IGymDbContext db) => _db = db;

    public async Task<IReadOnlyList<CardTypeDto>> Handle(ListCardTypesQuery request, CancellationToken cancellationToken)
    {
        var items = await _db.CardTypes.AsNoTracking().OrderByDescending(c => c.CreatedAt).ToListAsync(cancellationToken);
        return items.Select(CardTypeMapper.ToDto).ToList();
    }
}

public sealed class CreateCardTypeHandler : IRequestHandler<CreateCardTypeCommand, CardTypeDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public CreateCardTypeHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CardTypeDto> Handle(CreateCardTypeCommand request, CancellationToken cancellationToken)
    {
        var entity = new CardType
        {
            TenantId = _tenant.TenantId,
            StoreId = request.SharedAcrossStores ? 0 : _tenant.StoreId,
            Name = request.Name.Trim(),
            Kind = request.Kind,
            Price = request.Price,
            Times = request.Times,
            ValidDays = request.ValidDays,
            StoreScope = request.StoreScope,
            TimeRule = request.TimeRule,
            LeaveDays = request.LeaveDays,
            Status = Statuses.Active,
            CreatedBy = _tenant.UserId
        };
        _db.CardTypes.Add(entity);
        await _db.SaveChangesAsync(cancellationToken);
        return CardTypeMapper.ToDto(entity);
    }
}

public sealed class UpdateCardTypeHandler : IRequestHandler<UpdateCardTypeCommand, CardTypeDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public UpdateCardTypeHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<CardTypeDto> Handle(UpdateCardTypeCommand request, CancellationToken cancellationToken)
    {
        var entity = await _db.CardTypes.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.CardTypeNotFound, "卡种不存在");
        entity.Name = request.Name.Trim();
        entity.Kind = request.Kind;
        entity.Price = request.Price;
        entity.Times = request.Times;
        entity.ValidDays = request.ValidDays;
        entity.StoreScope = request.StoreScope;
        entity.TimeRule = request.TimeRule;
        entity.LeaveDays = request.LeaveDays;
        entity.StoreId = request.SharedAcrossStores ? 0 : _tenant.StoreId;
        await _db.SaveChangesAsync(cancellationToken);
        return CardTypeMapper.ToDto(entity);
    }
}

public sealed class ChangeCardTypeStatusHandler : IRequestHandler<ChangeCardTypeStatusCommand, CardTypeDto>
{
    private readonly IGymDbContext _db;
    public ChangeCardTypeStatusHandler(IGymDbContext db) => _db = db;

    public async Task<CardTypeDto> Handle(ChangeCardTypeStatusCommand request, CancellationToken cancellationToken)
    {
        if (request.Status is not (Statuses.Active or Statuses.Inactive))
            throw new BusinessException(ErrorCodes.ValidationFailed, "状态只能是 active 或 inactive");
        var entity = await _db.CardTypes.FirstOrDefaultAsync(c => c.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.CardTypeNotFound, "卡种不存在");
        entity.Status = request.Status;
        await _db.SaveChangesAsync(cancellationToken);
        return CardTypeMapper.ToDto(entity);
    }
}

public sealed class OpenMemberCardHandler : IRequestHandler<OpenMemberCardCommand, OpenMemberCardResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IDomainEventDispatcher _events;
    private readonly TimeProvider _time;

    public OpenMemberCardHandler(IGymDbContext db, ITenantContext tenant, IDomainEventDispatcher events, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _events = events;
        _time = time;
    }

    public async Task<OpenMemberCardResult> Handle(OpenMemberCardCommand request, CancellationToken cancellationToken)
    {
        var member = await _db.Members.FirstOrDefaultAsync(m => m.Id == request.MemberId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
        var cardType = await _db.CardTypes.FirstOrDefaultAsync(c => c.Id == request.CardTypeId && c.Status == Statuses.Active, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.CardTypeNotFound, "卡种不存在或已下架");

        var now = _time.GetUtcNow().UtcDateTime;
        decimal discount = 0;
        if (request.CouponId is long couponId)
            discount = await Gym.Application.Marketing.CouponRedeem.Apply(_db, member.Id, couponId, cardType.Price, now, cancellationToken);
        var due = Math.Round(cardType.Price - discount, 2, MidpointRounding.AwayFromZero);
        if (due < 0)
            due = 0;
        var payments = request.Payments ?? new List<PaymentInput>();
        var paid = payments.Sum(p => p.Amount);
        if (paid != due)
            throw new BusinessException(ErrorCodes.ValidationFailed, "支付金额与应付金额不一致");
        var immediate = request.ActivateMode == ActivateModes.Immediate;
        var card = new MemberCard
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            MemberId = member.Id,
            CardTypeId = cardType.Id,
            CardNo = NewNumber("C", now),
            RemainTimes = cardType.Kind is CardKinds.Times or CardKinds.PersonalTraining ? cardType.Times : null,
            Balance = cardType.Kind == CardKinds.StoredValue ? cardType.Price : 0,
            StartAt = immediate ? now : null,
            EndAt = immediate && cardType.ValidDays > 0 ? now.AddDays(cardType.ValidDays) : null,
            Status = immediate ? Statuses.Active : Statuses.Inactive,
            ActivateMode = request.ActivateMode,
            CreatedBy = _tenant.UserId
        };

        var order = new Order
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            OrderNo = NewNumber("O", now),
            MemberId = member.Id,
            OrderType = "card",
            TotalAmount = cardType.Price,
            DiscountAmount = discount,
            PaidAmount = paid,
            Status = Statuses.Paid,
            SalesId = request.SalesId,
            MemberCouponId = request.CouponId,
            CreatedBy = _tenant.UserId
        };
        order.Items.Add(new OrderItem
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            ItemType = "card",
            ItemId = cardType.Id,
            Qty = 1,
            Price = cardType.Price,
            Amount = cardType.Price,
            CreatedBy = _tenant.UserId
        });
        foreach (var payment in payments)
        {
            order.Payments.Add(new Payment
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                Channel = payment.Channel,
                Amount = payment.Amount,
                PaidAt = now,
                Status = Statuses.Paid,
                CreatedBy = _tenant.UserId
            });
        }

        _db.Orders.Add(order);
        _db.MemberCards.Add(card);
        _db.CardOperations.Add(new CardOperation
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            MemberCard = card,
            OpType = "open",
            Amount = cardType.Price,
            OperatorId = _tenant.UserId,
            After = JsonSerializer.Serialize(new
            {
                card.Status,
                card.RemainTimes,
                card.Balance,
                card.StartAt,
                card.EndAt,
                card.ActivateMode
            }, JsonDefaults.Options),
            CreatedBy = _tenant.UserId
        });

        await _db.SaveChangesAsync(cancellationToken);
        if (cardType.Kind == CardKinds.PersonalTraining)
        {
            PtPackageSync.Create(_db, _tenant, card, cardType.Times ?? 0);
            await _db.SaveChangesAsync(cancellationToken);
        }
        await _events.PublishAsync(new CardOpenedEvent(card.Id, member.Id, cardType.Id, now), cancellationToken);
        return new OpenMemberCardResult(order.Id, card.Id, Statuses.Paid);
    }

    private static string NewNumber(string prefix, DateTime now)
    {
        var n = RandomNumberGenerator.GetInt32(0, 100_000_000);
        return $"{prefix}{now:yyyyMMddHHmmss}{n:00000000}";
    }
}

public sealed class ListMemberCardsHandler : IRequestHandler<ListMemberCardsQuery, IReadOnlyList<MemberCardDto>>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;
    public ListMemberCardsHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<IReadOnlyList<MemberCardDto>> Handle(ListMemberCardsQuery request, CancellationToken cancellationToken)
    {
        var query = from card in _db.MemberCards.AsNoTracking()
                    join type in _db.CardTypes.AsNoTracking() on card.CardTypeId equals type.Id into types
                    from type in types.DefaultIfEmpty()
                    select new { card, type };
        if (request.MemberId is not null)
            query = query.Where(x => x.card.MemberId == request.MemberId);
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(x => x.card.Status == request.Status);
        if (request.ExpiringSoon)
        {
            var until = _time.GetUtcNow().UtcDateTime.AddDays(7);
            query = query.Where(x => x.card.EndAt != null && x.card.EndAt <= until);
        }

        var rows = await query.OrderByDescending(x => x.card.CreatedAt).ToListAsync(cancellationToken);
        return rows.Select(x => CardTypeMapper.ToCardDto(x.card, x.type?.Name, x.type?.Kind)).ToList();
    }
}

public sealed class GetMemberCardHandler : IRequestHandler<GetMemberCardQuery, MemberCardDetailDto>
{
    private readonly IGymDbContext _db;
    public GetMemberCardHandler(IGymDbContext db) => _db = db;

    public async Task<MemberCardDetailDto> Handle(GetMemberCardQuery request, CancellationToken cancellationToken)
    {
        var row = await (
            from card in _db.MemberCards.AsNoTracking()
            join type in _db.CardTypes.AsNoTracking() on card.CardTypeId equals type.Id into types
            from type in types.DefaultIfEmpty()
            where card.Id == request.Id
            select new { card, type }).FirstOrDefaultAsync(cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberCardNotFound, "会员卡不存在");

        var ops = await _db.CardOperations.AsNoTracking()
            .Where(o => o.MemberCardId == row.card.Id)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new CardOperationDto(o.Id, o.OpType, o.Amount, o.Before, o.After, o.CreatedAt, o.OperatorId))
            .ToListAsync(cancellationToken);
        return new MemberCardDetailDto(CardTypeMapper.ToCardDto(row.card, row.type?.Name, row.type?.Kind), ops);
    }
}

internal static class PtPackageSync
{
    public static void Create(IGymDbContext db, ITenantContext tenant, MemberCard card, int lessons)
    {
        db.PtPackages.Add(new PtPackage
        {
            TenantId = tenant.TenantId,
            StoreId = tenant.StoreId,
            MemberId = card.MemberId,
            MemberCardId = card.Id,
            TotalLessons = lessons,
            RemainLessons = lessons,
            CreatedBy = tenant.UserId
        });
    }

    public static async Task AddLessonsAsync(IGymDbContext db, ITenantContext tenant, MemberCard card, int lessons, CancellationToken cancellationToken)
    {
        var package = await db.PtPackages.FirstOrDefaultAsync(item => item.MemberCardId == card.Id, cancellationToken);
        if (package is null)
        {
            db.PtPackages.Add(new PtPackage
            {
                TenantId = tenant.TenantId,
                StoreId = card.StoreId,
                MemberId = card.MemberId,
                MemberCardId = card.Id,
                TotalLessons = card.RemainTimes ?? lessons,
                RemainLessons = card.RemainTimes ?? lessons,
                CreatedBy = tenant.UserId
            });
            return;
        }

        package.TotalLessons += lessons;
        package.RemainLessons += lessons;
    }

    public static async Task ResetAsync(IGymDbContext db, ITenantContext tenant, MemberCard card, int lessons, CancellationToken cancellationToken)
    {
        var package = await db.PtPackages.FirstOrDefaultAsync(item => item.MemberCardId == card.Id, cancellationToken);
        if (package is null)
        {
            Create(db, tenant, card, lessons);
            return;
        }

        package.MemberId = card.MemberId;
        package.TotalLessons = lessons;
        package.RemainLessons = lessons;
    }

    public static async Task ClearRemainAsync(IGymDbContext db, long memberCardId, CancellationToken cancellationToken)
    {
        var packages = await db.PtPackages.Where(item => item.MemberCardId == memberCardId).ToListAsync(cancellationToken);
        foreach (var package in packages)
            package.RemainLessons = 0;
    }
}

internal static class CardTypeMapper
{
    public static CardTypeDto ToDto(CardType entity) => new(
        entity.Id, entity.Name, entity.Kind, entity.Price, entity.Times, entity.ValidDays,
        entity.StoreScope, entity.TimeRule, entity.LeaveDays, entity.Status, entity.CreatedAt);

    public static MemberCardDto ToCardDto(MemberCard card, string? name, string? kind) => new(
        card.Id, card.MemberId, card.CardTypeId, name, card.CardNo, kind, card.RemainTimes,
        card.Balance, card.StartAt, card.EndAt, card.Status, card.ActivateMode);
}
