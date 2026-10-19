using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Clients;
using Gym.Application.Common;
using Gym.Application.Marketing;
using Gym.Domain.Cards;
using Gym.Domain.Finance;
using Gym.Domain.Members;
using Gym.Domain.Operations;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Finance;

public record DeskCardDto(
    long Id,
    string CardNo,
    string Name,
    string Kind,
    int? RemainTimes,
    decimal Balance,
    DateTime? EndAt,
    string Status,
    bool Expired,
    bool OnLeave);

public record DeskMemberDto(
    long Id,
    string Name,
    string Phone,
    string Status,
    string? AvatarUrl,
    long? MatchedCardId,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<DeskCardDto> Cards);

public record DeskReceiptLineDto(string Name, int Qty, decimal Price, decimal Amount);

public record DeskReceiptPayDto(string Channel, decimal Amount);

public record DeskReceiptDto(
    long OrderId,
    string OrderNo,
    string OrderType,
    long? MemberId,
    string? MemberName,
    string? Remark,
    decimal TotalAmount,
    decimal DiscountAmount,
    decimal PaidAmount,
    decimal Recognized,
    string Status,
    DateTime CreatedAt,
    string StoreName,
    IReadOnlyList<DeskReceiptLineDto> Lines,
    IReadOnlyList<DeskReceiptPayDto> Payments);

public record DeskLogDto(
    long OrderId,
    string OrderNo,
    string OrderType,
    string? MemberName,
    string Summary,
    decimal Amount,
    string Status,
    DateTime CreatedAt,
    bool CanVoid);

public record LookupDeskMemberQuery(string Q) : IRequest<DeskMemberDto>;

public record ListDeskTodayQuery : IRequest<IReadOnlyList<DeskLogDto>>;

public record GetDeskReceiptQuery(long OrderId) : IRequest<DeskReceiptDto>;

public record DeductTimesCommand(long MemberCardId, int Count, string? Item, string? Remark) : IRequest<DeskReceiptDto>;

public record DeductBalanceCommand(long MemberCardId, decimal Amount, string? Remark) : IRequest<DeskReceiptDto>;

public record VoidDeskOrderCommand(long OrderId, string? Reason) : IRequest<DeskReceiptDto>;

public sealed class LookupDeskMemberQueryValidator : AbstractValidator<LookupDeskMemberQuery>
{
    public LookupDeskMemberQueryValidator() =>
        RuleFor(x => x.Q).NotEmpty().MaximumLength(64).WithMessage("请刷卡或输入手机号、会员码");
}

public sealed class DeductTimesCommandValidator : AbstractValidator<DeductTimesCommand>
{
    public DeductTimesCommandValidator()
    {
        RuleFor(x => x.MemberCardId).GreaterThan(0);
        RuleFor(x => x.Count).InclusiveBetween(1, 99).WithMessage("扣次数量为 1 到 99");
        RuleFor(x => x.Item).MaximumLength(40);
        RuleFor(x => x.Remark).MaximumLength(200);
    }
}

public sealed class DeductBalanceCommandValidator : AbstractValidator<DeductBalanceCommand>
{
    public DeductBalanceCommandValidator()
    {
        RuleFor(x => x.MemberCardId).GreaterThan(0);
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("扣款金额必须大于 0");
        RuleFor(x => x.Remark).MaximumLength(200);
    }
}

public sealed class VoidDeskOrderCommandValidator : AbstractValidator<VoidDeskOrderCommand>
{
    public VoidDeskOrderCommandValidator()
    {
        RuleFor(x => x.OrderId).GreaterThan(0);
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}

public sealed class LookupDeskMemberHandler : IRequestHandler<LookupDeskMemberQuery, DeskMemberDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly IPhoneProtector _phones;
    private readonly ICacheService _cache;
    private readonly TimeProvider _time;

    public LookupDeskMemberHandler(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones, ICacheService cache, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _phones = phones;
        _cache = cache;
        _time = time;
    }

    public async Task<DeskMemberDto> Handle(LookupDeskMemberQuery request, CancellationToken cancellationToken)
    {
        var q = request.Q.Trim();
        long? matchedCardId = null;
        Member? member = null;

        var card = await _db.MemberCards.Include(item => item.Member)
            .FirstOrDefaultAsync(item => item.CardNo == q, cancellationToken);
        if (card?.Member is not null)
        {
            member = card.Member;
            matchedCardId = card.Id;
        }

        member ??= await _db.Members.FirstOrDefaultAsync(item => item.QrCode == q, cancellationToken);

        if (member is null)
        {
            var cached = await _cache.GetAsync<long>(EntryCodes.CacheKey(_tenant.TenantId, q), cancellationToken);
            if (cached > 0)
                member = await _db.Members.FirstOrDefaultAsync(item => item.Id == cached, cancellationToken);
        }

        if (member is null && q.Length == 11 && q[0] == '1' && q.All(char.IsDigit))
        {
            var hash = _phones.Hash(q);
            member = await _db.Members.FirstOrDefaultAsync(item => item.PhoneHash == hash, cancellationToken);
        }

        if (member is null)
            throw new BusinessException(ErrorCodes.MemberNotFound, "没有找到会员");

        return await DeskMaps.Member(_db, _tenant, _phones, member, matchedCardId, _time.GetUtcNow().UtcDateTime, cancellationToken);
    }
}

public sealed class ListDeskTodayHandler : IRequestHandler<ListDeskTodayQuery, IReadOnlyList<DeskLogDto>>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;

    public ListDeskTodayHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<IReadOnlyList<DeskLogDto>> Handle(ListDeskTodayQuery request, CancellationToken cancellationToken)
    {
        var (start, end) = FinanceClock.DayRange(FinanceClock.ChinaToday(_time));
        var orders = await _db.Orders.AsNoTracking()
            .Where(item => DeskMaps.Types.Contains(item.OrderType) && item.CreatedAt >= start && item.CreatedAt < end)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        if (orders.Count == 0)
            return Array.Empty<DeskLogDto>();

        var ids = orders.Select(item => item.Id).ToList();
        var items = await _db.OrderItems.AsNoTracking().Where(item => ids.Contains(item.OrderId)).ToListAsync(cancellationToken);
        var names = await DeskMaps.LineNames(_db, items, cancellationToken);
        var members = await OrderMaps.MemberNames(_db, orders.Select(item => item.MemberId), cancellationToken);
        return orders.Select(order =>
        {
            var lines = items.Where(item => item.OrderId == order.Id).ToList();
            var summary = string.Join("、", lines.Select(item => names.GetValueOrDefault((item.ItemType, item.ItemId), item.ItemType)));
            if (string.IsNullOrWhiteSpace(summary))
                summary = order.Remark ?? order.OrderType;
            return new DeskLogDto(
                order.Id,
                order.OrderNo,
                order.OrderType,
                order.MemberId is long memberId ? members.GetValueOrDefault(memberId) : "散客",
                summary,
                FinanceRules.Round(order.TotalAmount - order.DiscountAmount),
                order.Status,
                order.CreatedAt,
                DeskMaps.CanVoid(order, start, end));
        }).ToList();
    }
}

public sealed class GetDeskReceiptHandler : IRequestHandler<GetDeskReceiptQuery, DeskReceiptDto>
{
    private readonly IGymDbContext _db;

    public GetDeskReceiptHandler(IGymDbContext db) => _db = db;

    public async Task<DeskReceiptDto> Handle(GetDeskReceiptQuery request, CancellationToken cancellationToken)
    {
        var order = await _db.Orders.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.OrderId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "订单不存在");
        return await DeskMaps.Receipt(_db, order, cancellationToken);
    }
}

public sealed class DeductTimesHandler : IRequestHandler<DeductTimesCommand, DeskReceiptDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public DeductTimesHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<DeskReceiptDto> Handle(DeductTimesCommand request, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var card = await DeskMaps.LoadCard(_db, request.MemberCardId, cancellationToken);
        var type = card.CardType!;
        var member = card.Member!;
        if (type.Kind != CardKinds.Times)
            throw new BusinessException(ErrorCodes.Conflict, "请选择次卡");
        DeskMaps.EnsureConsumable(member, card, now);
        if ((card.RemainTimes ?? 0) < request.Count)
            throw new BusinessException(ErrorCodes.InsufficientTimes, "剩余次数不足");

        var unit = type.Times is > 0 ? FinanceRules.Round(type.Price / type.Times.Value) : 0;
        var amount = FinanceRules.Round(unit * request.Count);
        var before = card.RemainTimes ?? 0;
        card.RemainTimes = before - request.Count;
        if (card.RemainTimes <= 0)
        {
            card.RemainTimes = 0;
            card.Status = Statuses.Depleted;
        }

        var remark = DeskMaps.Note(request.Item, request.Remark);
        var order = DeskMaps.NewOrder(_tenant, member.Id, "consume_times", amount, 0, 0, Statuses.Paid, remark, now);
        order.Items.Add(DeskMaps.Item(_tenant, "times", card.Id, request.Count, unit, amount));
        _db.Orders.Add(order);
        _db.CardOperations.Add(DeskMaps.Operation(_tenant, card, "consume", amount, before.ToString(), (card.RemainTimes ?? 0).ToString()));
        await _db.SaveChangesAsync(cancellationToken);
        if (amount > 0)
        {
            _db.RevenueRecognitions.Add(DeskMaps.Recognition(_tenant, card.Id, order.Id, "consume", amount, now));
            await _db.SaveChangesAsync(cancellationToken);
        }

        return await DeskMaps.Receipt(_db, order, cancellationToken);
    }
}

public sealed class DeductBalanceHandler : IRequestHandler<DeductBalanceCommand, DeskReceiptDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public DeductBalanceHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<DeskReceiptDto> Handle(DeductBalanceCommand request, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var amount = FinanceRules.Round(request.Amount);
        var card = await DeskMaps.LoadCard(_db, request.MemberCardId, cancellationToken);
        var member = card.Member!;
        if (card.CardType!.Kind != CardKinds.StoredValue)
            throw new BusinessException(ErrorCodes.Conflict, "请选择储值卡");
        DeskMaps.EnsureConsumable(member, card, now);
        if (card.Balance < amount)
            throw new BusinessException(ErrorCodes.Conflict, "储值余额不足");

        var before = card.Balance;
        card.Balance = FinanceRules.Round(card.Balance - amount);
        if (card.Balance <= 0)
        {
            card.Balance = 0;
            card.Status = Statuses.Depleted;
        }

        var order = DeskMaps.NewOrder(_tenant, member.Id, "consume_balance", amount, 0, amount, Statuses.Paid, DeskMaps.Note(null, request.Remark), now);
        order.Items.Add(DeskMaps.Item(_tenant, "balance", card.Id, 1, amount, amount));
        order.Payments.Add(new Payment
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            Channel = PayChannels.Balance,
            Amount = amount,
            TradeNo = card.Id.ToString(),
            PaidAt = now,
            Status = Statuses.Paid,
            CreatedBy = _tenant.UserId
        });
        _db.Orders.Add(order);
        _db.CardOperations.Add(DeskMaps.Operation(_tenant, card, "spend", amount, before.ToString("0.00"), card.Balance.ToString("0.00")));
        await _db.SaveChangesAsync(cancellationToken);
        _db.RevenueRecognitions.Add(DeskMaps.Recognition(_tenant, card.Id, order.Id, "consume", amount, now));
        await _db.SaveChangesAsync(cancellationToken);
        return await DeskMaps.Receipt(_db, order, cancellationToken);
    }
}

public sealed class VoidDeskOrderHandler : IRequestHandler<VoidDeskOrderCommand, DeskReceiptDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public VoidDeskOrderHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<DeskReceiptDto> Handle(VoidDeskOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(item => item.Id == request.OrderId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "订单不存在");
        if (!DeskMaps.Types.Contains(order.OrderType))
            throw new BusinessException(ErrorCodes.Conflict, "该订单不能在前台撤销");
        if (order.Status == Statuses.Refunded)
            throw new BusinessException(ErrorCodes.Conflict, "订单已撤销");
        if (order.Status != Statuses.Paid)
            throw new BusinessException(ErrorCodes.Conflict, "订单未完成，不能撤销");

        var (start, end) = FinanceClock.DayRange(FinanceClock.ChinaToday(_time));
        if (order.CreatedAt < start || order.CreatedAt >= end)
            throw new BusinessException(ErrorCodes.Conflict, "只能撤销当天的消费");
        if (await _db.Refunds.AnyAsync(item => item.OrderId == order.Id, cancellationToken))
            throw new BusinessException(ErrorCodes.Conflict, "订单已有退款，不能整单撤销");

        var now = _time.GetUtcNow().UtcDateTime;
        var items = await _db.OrderItems.Where(item => item.OrderId == order.Id).ToListAsync(cancellationToken);
        var payments = await _db.Payments.Where(item => item.OrderId == order.Id).ToListAsync(cancellationToken);

        foreach (var item in items.Where(item => item.ItemType == "times" && item.ItemId is not null))
            await RestoreTimes(item, cancellationToken);
        foreach (var item in items.Where(item => item.ItemType == "product" && item.ItemId is not null))
            await RestoreStock(item, cancellationToken);
        foreach (var payment in payments.Where(item => item.Channel == PayChannels.Balance))
            await OrderMoney.RestoreBalance(_db, payment, payment.Amount, cancellationToken);

        var recognitions = await _db.RevenueRecognitions.Where(item => item.OrderId == order.Id).ToListAsync(cancellationToken);
        foreach (var row in recognitions)
            _db.RevenueRecognitions.Add(DeskMaps.Recognition(_tenant, row.MemberCardId, order.Id, "void", FinanceRules.Round(-row.Amount), now));

        if (order.MemberCouponId is long couponId)
        {
            var coupon = await _db.MemberCoupons.FirstOrDefaultAsync(item => item.Id == couponId, cancellationToken);
            if (coupon is not null && coupon.Status == CouponStatuses.Used)
                coupon.Status = CouponStatuses.Unused;
        }

        if (order.OrderType == "retail" && order.MemberId is long memberId)
        {
            var points = MarketingRules.PointsForPayment(order.PaidAmount);
            if (points > 0)
                await PointBook.Add(_db, _tenant, memberId, -points, "撤销消费", cancellationToken);
        }

        foreach (var payment in payments)
        {
            _db.Refunds.Add(new Refund
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                OrderId = order.Id,
                PaymentId = payment.Id,
                Amount = payment.Amount,
                Reason = string.IsNullOrWhiteSpace(request.Reason) ? "前台撤销" : request.Reason.Trim(),
                Status = Statuses.Refunded,
                CreatedBy = _tenant.UserId
            });
        }

        if (payments.Count == 0)
        {
            _db.Refunds.Add(new Refund
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                OrderId = order.Id,
                Amount = 0,
                Reason = string.IsNullOrWhiteSpace(request.Reason) ? "前台撤销" : request.Reason.Trim(),
                Status = Statuses.Refunded,
                CreatedBy = _tenant.UserId
            });
        }

        order.Status = Statuses.Refunded;
        await _db.SaveChangesAsync(cancellationToken);
        return await DeskMaps.Receipt(_db, order, cancellationToken);
    }

    private async Task RestoreTimes(OrderItem item, CancellationToken cancellationToken)
    {
        var card = await _db.MemberCards.FirstOrDefaultAsync(row => row.Id == item.ItemId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberCardNotFound, "会员卡不存在");
        var before = card.RemainTimes ?? 0;
        card.RemainTimes = before + item.Qty;
        if (card.Status == Statuses.Depleted)
            card.Status = Statuses.Active;
        _db.CardOperations.Add(DeskMaps.Operation(_tenant, card, "void", 0, before.ToString(), (card.RemainTimes ?? 0).ToString()));
    }

    private async Task RestoreStock(OrderItem item, CancellationToken cancellationToken)
    {
        var product = await _db.Products.FirstOrDefaultAsync(row => row.Id == item.ItemId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "商品不存在");
        product.Stock += item.Qty;
        _db.StockLedgers.Add(new StockLedger
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            ProductId = product.Id,
            Change = item.Qty,
            Type = StockChangeTypes.Void,
            CreatedBy = _tenant.UserId
        });
    }
}

internal static class DeskMaps
{
    public static readonly string[] Types = ["consume_times", "consume_balance", "retail"];

    public static async Task<MemberCard> LoadCard(IGymDbContext db, long id, CancellationToken cancellationToken)
    {
        var card = await db.MemberCards.Include(item => item.CardType).Include(item => item.Member)
            .FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberCardNotFound, "会员卡不存在");
        if (card.CardType is null || card.Member is null)
            throw new BusinessException(ErrorCodes.MemberCardNotFound, "会员卡不存在");
        return card;
    }

    public static void EnsureConsumable(Member member, MemberCard card, DateTime now)
    {
        if (member.Status == Statuses.Blacklist)
            throw new BusinessException(ErrorCodes.Conflict, "会员在黑名单中");
        if (member.Status == Statuses.Disabled)
            throw new BusinessException(ErrorCodes.Conflict, "会员已停用");
        if (card.Status == Statuses.Frozen)
            throw new BusinessException(ErrorCodes.Conflict, "会员卡请假中");
        if (card.Status == Statuses.Expired || (card.EndAt is not null && card.EndAt < now))
            throw new BusinessException(ErrorCodes.CardExpired, "卡已过期");
        if (card.Status != Statuses.Active)
            throw new BusinessException(ErrorCodes.Conflict, "会员卡当前不可消费");
    }

    public static string? Note(string? item, string? remark)
    {
        var parts = new[] { item, remark }.Where(value => !string.IsNullOrWhiteSpace(value)).Select(value => value!.Trim());
        var text = string.Join(" ", parts);
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    public static Order NewOrder(ITenantContext tenant, long memberId, string orderType, decimal total, decimal discount, decimal paid, string status, string? remark, DateTime now) => new()
    {
        TenantId = tenant.TenantId,
        StoreId = tenant.StoreId,
        OrderNo = OrderMaps.NewNumber(now),
        MemberId = memberId,
        OrderType = orderType,
        TotalAmount = total,
        DiscountAmount = discount,
        PaidAmount = paid,
        Status = status,
        Remark = remark,
        CreatedBy = tenant.UserId
    };

    public static OrderItem Item(ITenantContext tenant, string itemType, long itemId, int qty, decimal price, decimal amount) => new()
    {
        TenantId = tenant.TenantId,
        StoreId = tenant.StoreId,
        ItemType = itemType,
        ItemId = itemId,
        Qty = qty,
        Price = price,
        Amount = amount,
        CreatedBy = tenant.UserId
    };

    public static CardOperation Operation(ITenantContext tenant, MemberCard card, string opType, decimal amount, string before, string after) => new()
    {
        TenantId = tenant.TenantId,
        StoreId = tenant.StoreId,
        MemberCard = card,
        OpType = opType,
        Amount = amount,
        Before = before,
        After = after,
        OperatorId = tenant.UserId,
        CreatedBy = tenant.UserId
    };

    public static RevenueRecognition Recognition(ITenantContext tenant, long cardId, long orderId, string source, decimal amount, DateTime now) => new()
    {
        TenantId = tenant.TenantId,
        StoreId = tenant.StoreId,
        MemberCardId = cardId,
        OrderId = orderId,
        SourceType = source,
        Amount = amount,
        RecognizedAt = now,
        CreatedBy = tenant.UserId
    };

    public static bool CanVoid(Order order, DateTime start, DateTime end) =>
        order.Status == Statuses.Paid
        && Types.Contains(order.OrderType)
        && order.CreatedAt >= start
        && order.CreatedAt < end;

    public static async Task<DeskMemberDto> Member(IGymDbContext db, ITenantContext tenant, IPhoneProtector phones, Member member, long? matchedCardId, DateTime now, CancellationToken cancellationToken)
    {
        var cards = await db.MemberCards.AsNoTracking().Include(item => item.CardType)
            .Where(item => item.MemberId == member.Id)
            .OrderByDescending(item => item.CreatedAt)
            .ToListAsync(cancellationToken);
        var views = cards.Select(card =>
        {
            var expired = card.Status == Statuses.Expired || (card.EndAt is not null && card.EndAt < now && card.Status != Statuses.Inactive);
            var onLeave = card.Status == Statuses.Frozen;
            return new DeskCardDto(
                card.Id,
                card.CardNo,
                card.CardType?.Name ?? "会员卡",
                card.CardType?.Kind ?? "",
                card.RemainTimes,
                card.Balance,
                card.EndAt,
                card.Status,
                expired,
                onLeave);
        }).ToList();

        var warnings = new List<string>();
        if (member.Status == Statuses.Blacklist)
            warnings.Add("黑名单");
        if (member.Status == Statuses.Disabled)
            warnings.Add("已停用");
        if (views.Any(item => item.Expired))
            warnings.Add("有卡已过期");
        if (views.Any(item => item.OnLeave))
            warnings.Add("请假中");

        return new DeskMemberDto(
            member.Id,
            member.Name,
            MemberMapper.DisplayPhone(member, tenant, phones),
            member.Status,
            member.AvatarUrl,
            matchedCardId,
            warnings,
            views);
    }

    public static async Task<DeskReceiptDto> Receipt(IGymDbContext db, Order order, CancellationToken cancellationToken)
    {
        var items = await db.OrderItems.AsNoTracking().Where(item => item.OrderId == order.Id).ToListAsync(cancellationToken);
        var names = await LineNames(db, items, cancellationToken);
        var payments = await db.Payments.AsNoTracking().Where(item => item.OrderId == order.Id).ToListAsync(cancellationToken);
        var recognizedRows = await db.RevenueRecognitions.AsNoTracking().Where(item => item.OrderId == order.Id).Select(item => item.Amount).ToListAsync(cancellationToken);
        var memberName = order.MemberId is null
            ? "散客"
            : await db.Members.AsNoTracking().Where(item => item.Id == order.MemberId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken) ?? "会员";
        var storeName = await db.Stores.AsNoTracking().Where(item => item.Id == order.StoreId).Select(item => item.Name).FirstOrDefaultAsync(cancellationToken) ?? "门店";
        return new DeskReceiptDto(
            order.Id,
            order.OrderNo,
            order.OrderType,
            order.MemberId,
            memberName,
            order.Remark,
            order.TotalAmount,
            order.DiscountAmount,
            order.PaidAmount,
            FinanceRules.Round(recognizedRows.Sum()),
            order.Status,
            order.CreatedAt,
            storeName,
            items.Select(item => new DeskReceiptLineDto(names.GetValueOrDefault((item.ItemType, item.ItemId), item.ItemType), item.Qty, item.Price, item.Amount)).ToList(),
            payments.Select(item => new DeskReceiptPayDto(item.Channel, item.Amount)).ToList());
    }

    public static async Task<Dictionary<(string Type, long? Id), string>> LineNames(IGymDbContext db, IReadOnlyList<OrderItem> items, CancellationToken cancellationToken)
    {
        var map = new Dictionary<(string Type, long? Id), string>();
        var productIds = items.Where(item => item.ItemType == "product" && item.ItemId is not null).Select(item => item.ItemId!.Value).Distinct().ToList();
        if (productIds.Count > 0)
        {
            var products = await db.Products.AsNoTracking().Where(item => productIds.Contains(item.Id)).Select(item => new { item.Id, item.Name }).ToListAsync(cancellationToken);
            foreach (var product in products)
                map[("product", product.Id)] = product.Name;
        }

        var cardIds = items.Where(item => item.ItemType is "times" or "balance" && item.ItemId is not null).Select(item => item.ItemId!.Value).Distinct().ToList();
        if (cardIds.Count > 0)
        {
            var cards = await (
                from card in db.MemberCards.AsNoTracking()
                join type in db.CardTypes.AsNoTracking() on card.CardTypeId equals type.Id
                where cardIds.Contains(card.Id)
                select new { card.Id, type.Name }).ToListAsync(cancellationToken);
            foreach (var card in cards)
            {
                map[("times", card.Id)] = card.Name;
                map[("balance", card.Id)] = card.Name;
            }
        }

        return map;
    }
}
