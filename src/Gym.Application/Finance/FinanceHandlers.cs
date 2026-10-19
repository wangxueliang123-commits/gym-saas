using System.Text.Json;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Application.Marketing;
using Gym.Domain.Cards;
using Gym.Domain.Finance;
using Gym.Domain.Operations;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Finance;

public record PaymentLine(string Channel, decimal Amount);

public record PosLine(string? ItemType, long? ItemId, int Qty, decimal Price);

public record OrderItemDto(long Id, string ItemType, long? ItemId, int Qty, decimal Price, decimal Amount);

public record PaymentDto(long Id, string Channel, decimal Amount, string? TradeNo, DateTime? PaidAt, string Status);

public record RefundDto(long Id, long? PaymentId, decimal Amount, string? Reason, string Status, DateTime CreatedAt);

public record OrderDto(
    long Id,
    string OrderNo,
    long? MemberId,
    string? MemberName,
    string OrderType,
    decimal TotalAmount,
    decimal DiscountAmount,
    decimal PaidAmount,
    decimal RefundedAmount,
    string Status,
    DateTime CreatedAt);

public record OrderDetailDto(
    OrderDto Order,
    IReadOnlyList<OrderItemDto> Items,
    IReadOnlyList<PaymentDto> Payments,
    IReadOnlyList<RefundDto> Refunds);

public record ChannelTotalDto(string Channel, decimal Amount);

public record SourceTotalDto(string SourceType, decimal Amount);

public record KindTotalDto(string Kind, decimal Deferred, decimal Recognized);

public record RevenueReportDto(
    decimal Received,
    decimal Refunded,
    decimal NetReceived,
    decimal Recognized,
    IReadOnlyList<ChannelTotalDto> ByChannel,
    IReadOnlyList<SourceTotalDto> BySource);

public record DeferredRevenueDto(decimal Deferred, decimal Recognized, IReadOnlyList<KindTotalDto> ByKind);

public record DailyReportDto(
    string Date,
    int OrderCount,
    decimal Received,
    decimal Refunded,
    decimal Net,
    IReadOnlyList<ChannelTotalDto> Channels,
    decimal Recognized,
    bool Submitted,
    string? Note);

public record PosCheckoutResult(long OrderId, string OrderNo, string Status, decimal PaidAmount, decimal DueAmount, decimal DiscountAmount);

public record RefundOrderResult(long RefundId, string OrderStatus, decimal RefundedAmount, decimal RefundableAmount);

public record ListOrdersQuery(string? Keyword, string? Status, string? OrderType, long? MemberId, DateTime? From, DateTime? To, int Page, int PageSize) : IRequest<PagedResult<OrderDto>>;

public record GetOrderQuery(long Id) : IRequest<OrderDetailDto>;

public record PayOrderCommand(long Id, List<PaymentLine> Payments) : IRequest<OrderDetailDto>;

public record RefundOrderCommand(long Id, decimal Amount, string? Reason, long? PaymentId) : IRequest<RefundOrderResult>;

public record PosCheckoutCommand(long? MemberId, List<PosLine> Items, List<PaymentLine> Payments, long? MemberCouponId = null, string? Remark = null) : IRequest<PosCheckoutResult>;

public record RevenueReportQuery(DateTime? From, DateTime? To) : IRequest<RevenueReportDto>;

public record DeferredRevenueQuery : IRequest<DeferredRevenueDto>;

public record DailySettlementQuery(DateTime? Date) : IRequest<DailyReportDto>;

public record SubmitDailySettlementCommand(DateTime Date, string? Note) : IRequest<DailyReportDto>;

public sealed class PayOrderCommandValidator : AbstractValidator<PayOrderCommand>
{
    public PayOrderCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Payments).NotEmpty().WithMessage("请填写支付明细");
        RuleForEach(x => x.Payments).ChildRules(line =>
        {
            line.RuleFor(item => item.Channel).Must(channel => PayChannels.All.Contains(channel)).WithMessage("支付渠道无效");
            line.RuleFor(item => item.Amount).GreaterThan(0).WithMessage("支付金额必须大于 0");
        });
    }
}

public sealed class RefundOrderCommandValidator : AbstractValidator<RefundOrderCommand>
{
    public RefundOrderCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Amount).GreaterThan(0).WithMessage("退款金额必须大于 0");
        RuleFor(x => x.Reason).MaximumLength(200);
    }
}

public sealed class PosCheckoutCommandValidator : AbstractValidator<PosCheckoutCommand>
{
    public PosCheckoutCommandValidator()
    {
        RuleFor(x => x.Items).NotEmpty().WithMessage("请填写商品");
        RuleForEach(x => x.Items).ChildRules(line =>
        {
            line.RuleFor(item => item.Qty).GreaterThan(0).WithMessage("数量必须大于 0");
            line.RuleFor(item => item.Price).GreaterThanOrEqualTo(0).WithMessage("单价不能为负");
        });
        RuleFor(x => x.MemberCouponId).GreaterThan(0).When(x => x.MemberCouponId is not null);
        RuleFor(x => x.Remark).MaximumLength(200);
        RuleFor(x => x.Payments).NotEmpty().When(x => x.MemberCouponId is null).WithMessage("请填写支付明细");
        RuleForEach(x => x.Payments).ChildRules(line =>
        {
            line.RuleFor(item => item.Channel).Must(channel => PayChannels.All.Contains(channel)).WithMessage("支付渠道无效");
            line.RuleFor(item => item.Amount).GreaterThan(0).WithMessage("支付金额必须大于 0");
        });
    }
}

public sealed class SubmitDailySettlementCommandValidator : AbstractValidator<SubmitDailySettlementCommand>
{
    public SubmitDailySettlementCommandValidator()
    {
        RuleFor(x => x.Date).Must(value => value != default).WithMessage("请选择日期");
        RuleFor(x => x.Note).MaximumLength(200);
    }
}

public sealed class ListOrdersHandler : IRequestHandler<ListOrdersQuery, PagedResult<OrderDto>>
{
    private readonly IGymDbContext _db;
    public ListOrdersHandler(IGymDbContext db) => _db = db;

    public async Task<PagedResult<OrderDto>> Handle(ListOrdersQuery request, CancellationToken cancellationToken)
    {
        var (page, pageSize) = Paging.Normalize(request.Page, request.PageSize);
        var query = _db.Orders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(request.Status))
            query = query.Where(item => item.Status == request.Status);
        if (!string.IsNullOrWhiteSpace(request.OrderType))
            query = query.Where(item => item.OrderType == request.OrderType);
        if (request.MemberId is not null)
            query = query.Where(item => item.MemberId == request.MemberId);
        if (request.From is DateTime from)
            query = query.Where(item => item.CreatedAt >= FinanceClock.Start(from));
        if (request.To is DateTime to)
            query = query.Where(item => item.CreatedAt < FinanceClock.End(to));
        if (!string.IsNullOrWhiteSpace(request.Keyword))
        {
            var keyword = request.Keyword.Trim();
            var memberIds = await _db.Members.AsNoTracking().Where(item => item.Name.Contains(keyword)).Select(item => item.Id).ToListAsync(cancellationToken);
            query = query.Where(item => item.OrderNo.Contains(keyword) || (item.MemberId != null && memberIds.Contains(item.MemberId.Value)));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query.OrderByDescending(item => item.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);
        var names = await OrderMaps.MemberNames(_db, rows.Select(item => item.MemberId), cancellationToken);
        var refunded = await OrderMaps.RefundedByOrder(_db, rows.Select(item => item.Id), cancellationToken);
        return new PagedResult<OrderDto>
        {
            Items = rows.Select(item => OrderMaps.ToDto(item, names, refunded.GetValueOrDefault(item.Id))).ToList(),
            Total = total,
            Page = page,
            PageSize = pageSize
        };
    }
}

public sealed class GetOrderHandler : IRequestHandler<GetOrderQuery, OrderDetailDto>
{
    private readonly IGymDbContext _db;
    public GetOrderHandler(IGymDbContext db) => _db = db;

    public async Task<OrderDetailDto> Handle(GetOrderQuery request, CancellationToken cancellationToken)
    {
        var order = await _db.Orders.AsNoTracking().FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "订单不存在");
        return await OrderMaps.Detail(_db, order, cancellationToken);
    }
}

public sealed class PayOrderHandler : IRequestHandler<PayOrderCommand, OrderDetailDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public PayOrderHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<OrderDetailDto> Handle(PayOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "订单不存在");
        if (order.Status == Statuses.Refunded)
            throw new BusinessException(ErrorCodes.Conflict, "订单已退款");
        var unpaid = FinanceRules.Unpaid(order.TotalAmount, order.DiscountAmount, order.PaidAmount);
        if (unpaid <= 0)
            throw new BusinessException(ErrorCodes.Conflict, "订单已付清");

        var now = _time.GetUtcNow().UtcDateTime;
        var incoming = FinanceRules.Round(request.Payments.Sum(item => item.Amount));
        if (incoming > unpaid)
            throw new BusinessException(ErrorCodes.ValidationFailed, "支付金额超出待付金额");
        await OrderMoney.EnsureMember(_db, order.MemberId, request.Payments, cancellationToken);
        var payments = await OrderMoney.CreatePayments(_db, _tenant, order.MemberId, request.Payments, now, cancellationToken);
        foreach (var payment in payments)
        {
            payment.OrderId = order.Id;
            _db.Payments.Add(payment);
        }

        order.PaidAmount = FinanceRules.Round(order.PaidAmount + incoming);
        if (FinanceRules.Unpaid(order.TotalAmount, order.DiscountAmount, order.PaidAmount) == 0)
        {
            order.Status = Statuses.Paid;
            await PointBook.AwardRetail(_db, _tenant, order.MemberId, order.OrderType, order.PaidAmount, cancellationToken);
        }
        await _db.SaveChangesAsync(cancellationToken);
        return await OrderMaps.Detail(_db, order, cancellationToken);
    }
}

public sealed class RefundOrderHandler : IRequestHandler<RefundOrderCommand, RefundOrderResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;

    public RefundOrderHandler(IGymDbContext db, ITenantContext tenant)
    {
        _db = db;
        _tenant = tenant;
    }

    public async Task<RefundOrderResult> Handle(RefundOrderCommand request, CancellationToken cancellationToken)
    {
        var order = await _db.Orders.FirstOrDefaultAsync(item => item.Id == request.Id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "订单不存在");
        var amount = FinanceRules.Round(request.Amount);
        var refunded = (await _db.Refunds.Where(item => item.OrderId == order.Id).Select(item => item.Amount).ToListAsync(cancellationToken)).Sum();
        var refundable = FinanceRules.Refundable(order.PaidAmount, refunded);
        if (amount > refundable)
            throw new BusinessException(ErrorCodes.Conflict, "退款金额超出可退余额");

        Payment? payment = null;
        if (request.PaymentId is long paymentId)
        {
            payment = await _db.Payments.FirstOrDefaultAsync(item => item.Id == paymentId && item.OrderId == order.Id, cancellationToken)
                ?? throw new BusinessException(ErrorCodes.NotFound, "支付记录不存在");
            var used = (await _db.Refunds.Where(item => item.PaymentId == payment.Id).Select(item => item.Amount).ToListAsync(cancellationToken)).Sum();
            if (amount > FinanceRules.Refundable(payment.Amount, used))
                throw new BusinessException(ErrorCodes.Conflict, "退款金额超出该笔支付");
            if (payment.Channel == PayChannels.Balance)
                await OrderMoney.RestoreBalance(_db, payment, amount, cancellationToken);
        }

        var refund = new Refund
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            OrderId = order.Id,
            PaymentId = payment?.Id,
            Amount = amount,
            Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim(),
            Status = Statuses.Refunded,
            CreatedBy = _tenant.UserId
        };
        _db.Refunds.Add(refund);
        var totalRefunded = FinanceRules.Round(refunded + amount);
        var due = FinanceRules.Round(order.TotalAmount - order.DiscountAmount);
        var paid = FinanceRules.Round(order.PaidAmount);
        if (due > 0 && paid >= due && totalRefunded >= paid)
            order.Status = Statuses.Refunded;
        await _db.SaveChangesAsync(cancellationToken);
        return new RefundOrderResult(refund.Id, order.Status, totalRefunded, FinanceRules.Refundable(order.PaidAmount, totalRefunded));
    }
}

public sealed class PosCheckoutHandler : IRequestHandler<PosCheckoutCommand, PosCheckoutResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public PosCheckoutHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<PosCheckoutResult> Handle(PosCheckoutCommand request, CancellationToken cancellationToken)
    {
        if (request.MemberId is long memberId && !await _db.Members.AnyAsync(item => item.Id == memberId, cancellationToken))
            throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");

        var lines = new List<(string ItemType, long? ItemId, int Qty, decimal Price)>();
        var sold = new Dictionary<long, int>();
        foreach (var line in request.Items)
        {
            var itemType = string.IsNullOrWhiteSpace(line.ItemType) ? "retail" : line.ItemType.Trim();
            if (!string.Equals(itemType, "product", StringComparison.OrdinalIgnoreCase))
            {
                lines.Add((itemType, line.ItemId, line.Qty, FinanceRules.Round(line.Price)));
                continue;
            }

            if (line.ItemId is not long productId)
                throw new BusinessException(ErrorCodes.ValidationFailed, "请选择商品");
            var product = await _db.Products.FirstOrDefaultAsync(item => item.Id == productId, cancellationToken)
                ?? throw new BusinessException(ErrorCodes.NotFound, "商品不存在");
            sold[product.Id] = sold.GetValueOrDefault(product.Id) + line.Qty;
            if (product.Stock < sold[product.Id])
                throw new BusinessException(ErrorCodes.Conflict, "库存不足");
            lines.Add(("product", product.Id, line.Qty, product.Price));
        }

        var due = FinanceRules.Round(lines.Sum(item => item.Price * item.Qty));
        var now = _time.GetUtcNow().UtcDateTime;
        decimal discount = 0;
        if (request.MemberCouponId is long memberCouponId)
        {
            if (request.MemberId is not long couponMemberId)
                throw new BusinessException(ErrorCodes.ValidationFailed, "使用优惠券需要会员");
            discount = await CouponRedeem.Apply(_db, couponMemberId, memberCouponId, due, now, cancellationToken);
        }

        var payable = FinanceRules.Round(due - discount);
        var incoming = FinanceRules.Round(request.Payments.Sum(item => item.Amount));
        if (payable > 0 && request.Payments.Count == 0)
            throw new BusinessException(ErrorCodes.ValidationFailed, "请填写支付明细");
        if (incoming > payable)
            throw new BusinessException(ErrorCodes.ValidationFailed, "支付金额超出应收金额");
        if (sold.Count > 0 && incoming != payable)
            throw new BusinessException(ErrorCodes.ValidationFailed, "商品收银需要付清");

        await OrderMoney.EnsureMember(_db, request.MemberId, request.Payments, cancellationToken);
        var payments = await OrderMoney.CreatePayments(_db, _tenant, request.MemberId, request.Payments, now, cancellationToken);
        var order = new Order
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            OrderNo = OrderMaps.NewNumber(now),
            MemberId = request.MemberId,
            OrderType = "retail",
            TotalAmount = due,
            DiscountAmount = discount,
            PaidAmount = incoming,
            Status = incoming == payable ? Statuses.Paid : Statuses.Pending,
            Remark = string.IsNullOrWhiteSpace(request.Remark) ? null : request.Remark.Trim(),
            MemberCouponId = request.MemberCouponId,
            CreatedBy = _tenant.UserId
        };
        foreach (var line in lines)
        {
            var amount = FinanceRules.Round(line.Price * line.Qty);
            order.Items.Add(new OrderItem
            {
                TenantId = _tenant.TenantId,
                StoreId = _tenant.StoreId,
                ItemType = line.ItemType,
                ItemId = line.ItemId,
                Qty = line.Qty,
                Price = line.Price,
                Amount = amount,
                CreatedBy = _tenant.UserId
            });
        }

        if (order.Status == Statuses.Paid)
        {
            foreach (var (productId, qty) in sold)
                await OrderMoney.SellStock(_db, _tenant, productId, qty, cancellationToken);
            await PointBook.AwardRetail(_db, _tenant, order.MemberId, order.OrderType, order.PaidAmount, cancellationToken);
        }

        order.Payments = payments;
        _db.Orders.Add(order);
        await _db.SaveChangesAsync(cancellationToken);
        return new PosCheckoutResult(order.Id, order.OrderNo, order.Status, order.PaidAmount, payable, discount);
    }
}

public sealed class RevenueReportHandler : IRequestHandler<RevenueReportQuery, RevenueReportDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;
    public RevenueReportHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<RevenueReportDto> Handle(RevenueReportQuery request, CancellationToken cancellationToken)
    {
        var (start, end) = FinanceClock.ReportRange(request.From, request.To, _time);
        var payments = await _db.Payments.AsNoTracking()
            .Where(item => item.Status == Statuses.Paid && item.PaidAt != null && item.PaidAt >= start && item.PaidAt < end)
            .Select(item => new { item.Channel, item.Amount })
            .ToListAsync(cancellationToken);
        var refunds = await _db.Refunds.AsNoTracking()
            .Where(item => item.CreatedAt >= start && item.CreatedAt < end)
            .Select(item => item.Amount)
            .ToListAsync(cancellationToken);
        var recognized = await _db.RevenueRecognitions.AsNoTracking()
            .Where(item => item.RecognizedAt >= start && item.RecognizedAt < end)
            .Select(item => new { item.SourceType, item.Amount })
            .ToListAsync(cancellationToken);
        var received = FinanceRules.Round(payments.Sum(item => item.Amount));
        var refunded = FinanceRules.Round(refunds.Sum());
        return new RevenueReportDto(
            received,
            refunded,
            FinanceRules.Round(received - refunded),
            FinanceRules.Round(recognized.Sum(item => item.Amount)),
            payments.GroupBy(item => item.Channel).Select(group => new ChannelTotalDto(group.Key, FinanceRules.Round(group.Sum(item => item.Amount)))).ToList(),
            recognized.GroupBy(item => item.SourceType).Select(group => new SourceTotalDto(group.Key, FinanceRules.Round(group.Sum(item => item.Amount)))).ToList());
    }
}

public sealed class DeferredRevenueHandler : IRequestHandler<DeferredRevenueQuery, DeferredRevenueDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;
    public DeferredRevenueHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<DeferredRevenueDto> Handle(DeferredRevenueQuery request, CancellationToken cancellationToken)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        var cards = await (
            from card in _db.MemberCards.AsNoTracking()
            join type in _db.CardTypes.AsNoTracking() on card.CardTypeId equals type.Id
            where card.Status != Statuses.Refunded
            select new { card, type }).ToListAsync(cancellationToken);
        var recognitions = await _db.RevenueRecognitions.AsNoTracking()
            .Select(item => new { item.MemberCardId, item.Amount })
            .ToListAsync(cancellationToken);
        var recognizedByCard = recognitions.GroupBy(item => item.MemberCardId).ToDictionary(group => group.Key, group => group.Sum(item => item.Amount));
        var byKind = cards.GroupBy(item => item.type.Kind).Select(group =>
        {
            var deferred = FinanceRules.Round(group.Sum(item => MembershipRules.UnusedValue(item.card, item.type, now)));
            var recognized = FinanceRules.Round(group.Sum(item => recognizedByCard.GetValueOrDefault(item.card.Id)));
            return new KindTotalDto(group.Key, deferred, recognized);
        }).ToList();
        return new DeferredRevenueDto(
            FinanceRules.Round(byKind.Sum(item => item.Deferred)),
            FinanceRules.Round(recognitions.Sum(item => item.Amount)),
            byKind);
    }
}

public sealed class DailySettlementHandler : IRequestHandler<DailySettlementQuery, DailyReportDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;
    public DailySettlementHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<DailyReportDto> Handle(DailySettlementQuery request, CancellationToken cancellationToken)
    {
        var day = request.Date is DateTime value && value != default ? value.Date : FinanceClock.ChinaToday(_time);
        return await FinanceClock.BuildDaily(_db, day, cancellationToken);
    }
}

public sealed class SubmitDailySettlementHandler : IRequestHandler<SubmitDailySettlementCommand, DailyReportDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public SubmitDailySettlementHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<DailyReportDto> Handle(SubmitDailySettlementCommand request, CancellationToken cancellationToken)
    {
        var day = request.Date.Date;
        var (start, end) = FinanceClock.DayRange(day);
        var exists = await _db.DailySettlements.AnyAsync(item => item.BizDate >= start && item.BizDate < end, cancellationToken);
        if (exists)
            throw new BusinessException(ErrorCodes.Conflict, "该日已完成日结");

        var report = await FinanceClock.BuildDaily(_db, day, cancellationToken);
        var summary = JsonSerializer.Serialize(new
        {
            report.OrderCount,
            report.Received,
            report.Refunded,
            report.Net,
            report.Recognized,
            report.Channels,
            note = request.Note
        }, JsonDefaults.Options);
        _db.DailySettlements.Add(new DailySettlement
        {
            TenantId = _tenant.TenantId,
            StoreId = _tenant.StoreId,
            BizDate = start,
            Summary = summary,
            OperatorId = _tenant.UserId,
            CreatedBy = _tenant.UserId
        });
        await _db.SaveChangesAsync(cancellationToken);
        return report with { Submitted = true, Note = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim() };
    }
}

internal static class OrderMoney
{
    public static async Task EnsureMember(IGymDbContext db, long? memberId, IReadOnlyList<PaymentLine> payments, CancellationToken cancellationToken)
    {
        if (!payments.Any(item => item.Channel == PayChannels.Balance))
            return;
        if (memberId is null)
            throw new BusinessException(ErrorCodes.ValidationFailed, "余额支付需要会员");
        if (!await db.Members.AnyAsync(item => item.Id == memberId, cancellationToken))
            throw new BusinessException(ErrorCodes.MemberNotFound, "会员不存在");
    }

    public static async Task<List<Payment>> CreatePayments(
        IGymDbContext db,
        ITenantContext tenant,
        long? memberId,
        IReadOnlyList<PaymentLine> lines,
        DateTime now,
        CancellationToken cancellationToken)
    {
        var payments = new List<Payment>();
        foreach (var line in lines)
        {
            string? tradeNo = null;
            if (line.Channel == PayChannels.Balance)
                tradeNo = (await ChargeBalance(db, memberId!.Value, line.Amount, now, cancellationToken)).ToString();
            payments.Add(new Payment
            {
                TenantId = tenant.TenantId,
                StoreId = tenant.StoreId,
                Channel = line.Channel,
                Amount = FinanceRules.Round(line.Amount),
                TradeNo = tradeNo,
                PaidAt = now,
                Status = Statuses.Paid,
                CreatedBy = tenant.UserId
            });
        }

        return payments;
    }

    public static async Task RestoreBalance(IGymDbContext db, Payment payment, decimal amount, CancellationToken cancellationToken)
    {
        if (!long.TryParse(payment.TradeNo, out var cardId))
            throw new BusinessException(ErrorCodes.Conflict, "找不到储值卡，无法退回余额");
        var card = await db.MemberCards.FirstOrDefaultAsync(item => item.Id == cardId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberCardNotFound, "会员卡不存在");
        card.Balance = FinanceRules.Round(card.Balance + amount);
        if (card.Status == Statuses.Depleted)
            card.Status = Statuses.Active;
    }

    private static async Task<long> ChargeBalance(IGymDbContext db, long memberId, decimal amount, DateTime now, CancellationToken cancellationToken)
    {
        var rows = await (
            from card in db.MemberCards
            join type in db.CardTypes on card.CardTypeId equals type.Id
            where card.MemberId == memberId && type.Kind == CardKinds.StoredValue
            orderby card.Balance descending
            select card).ToListAsync(cancellationToken);
        var target = rows.FirstOrDefault(card => card.Status == Statuses.Active && card.Balance >= amount && (card.EndAt is null || card.EndAt >= now))
            ?? throw new BusinessException(ErrorCodes.Conflict, "储值余额不足");
        target.Balance = FinanceRules.Round(target.Balance - amount);
        if (target.Balance <= 0)
        {
            target.Balance = 0;
            target.Status = Statuses.Depleted;
        }

        return target.Id;
    }

    public static async Task SellStock(IGymDbContext db, ITenantContext tenant, long productId, int qty, CancellationToken cancellationToken)
    {
        var product = await db.Products.FirstOrDefaultAsync(item => item.Id == productId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.NotFound, "商品不存在");
        if (product.Stock < qty)
            throw new BusinessException(ErrorCodes.Conflict, "库存不足");
        product.Stock -= qty;
        db.StockLedgers.Add(new StockLedger
        {
            TenantId = tenant.TenantId,
            StoreId = tenant.StoreId,
            ProductId = product.Id,
            Change = -qty,
            Type = StockChangeTypes.Sale,
            CreatedBy = tenant.UserId
        });
    }
}

internal static class FinanceClock
{
    public static DateTime ChinaToday(TimeProvider time) =>
        AppClock.ToChina(time.GetUtcNow().UtcDateTime).Date;

    public static (DateTime Start, DateTime End) DayRange(DateTime chinaDate)
    {
        var start = AppClock.ChinaToUtc(DateTime.SpecifyKind(chinaDate.Date, DateTimeKind.Unspecified));
        return (start, start.AddDays(1));
    }

    public static DateTime Start(DateTime value) =>
        value.TimeOfDay == TimeSpan.Zero
            ? AppClock.ChinaToUtc(DateTime.SpecifyKind(value.Date, DateTimeKind.Unspecified))
            : AsUtc(value);

    public static DateTime End(DateTime value) =>
        value.TimeOfDay == TimeSpan.Zero
            ? AppClock.ChinaToUtc(DateTime.SpecifyKind(value.Date.AddDays(1), DateTimeKind.Unspecified))
            : AsUtc(value);

    public static (DateTime Start, DateTime End) ReportRange(DateTime? from, DateTime? to, TimeProvider time)
    {
        var today = ChinaToday(time);
        var startDay = from is DateTime fromValue && fromValue != default ? fromValue : today.AddDays(-30);
        var endDay = to is DateTime toValue && toValue != default ? toValue : today;
        return (Start(startDay), End(endDay));
    }

    public static async Task<DailyReportDto> BuildDaily(IGymDbContext db, DateTime chinaDate, CancellationToken cancellationToken)
    {
        var (start, end) = DayRange(chinaDate);
        var orders = await db.Orders.AsNoTracking().CountAsync(item => item.CreatedAt >= start && item.CreatedAt < end, cancellationToken);
        var payments = await db.Payments.AsNoTracking()
            .Where(item => item.Status == Statuses.Paid && item.PaidAt != null && item.PaidAt >= start && item.PaidAt < end)
            .Select(item => new { item.Channel, item.Amount })
            .ToListAsync(cancellationToken);
        var refundAmounts = await db.Refunds.AsNoTracking()
            .Where(item => item.CreatedAt >= start && item.CreatedAt < end)
            .Select(item => item.Amount)
            .ToListAsync(cancellationToken);
        var recognizedAmounts = await db.RevenueRecognitions.AsNoTracking()
            .Where(item => item.RecognizedAt >= start && item.RecognizedAt < end)
            .Select(item => item.Amount)
            .ToListAsync(cancellationToken);
        var refunded = refundAmounts.Sum();
        var recognized = recognizedAmounts.Sum();
        var saved = await db.DailySettlements.AsNoTracking()
            .Where(item => item.BizDate >= start && item.BizDate < end)
            .OrderByDescending(item => item.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        var received = FinanceRules.Round(payments.Sum(item => item.Amount));
        refunded = FinanceRules.Round(refunded);
        string? note = null;
        if (!string.IsNullOrWhiteSpace(saved?.Summary))
        {
            try
            {
                using var doc = JsonDocument.Parse(saved.Summary);
                if (doc.RootElement.TryGetProperty("note", out var noteElement) && noteElement.ValueKind == JsonValueKind.String)
                    note = noteElement.GetString();
            }
            catch (JsonException)
            {
            }
        }

        return new DailyReportDto(
            chinaDate.ToString("yyyy-MM-dd"),
            orders,
            received,
            refunded,
            FinanceRules.Round(received - refunded),
            payments.GroupBy(item => item.Channel).Select(group => new ChannelTotalDto(group.Key, FinanceRules.Round(group.Sum(item => item.Amount)))).ToList(),
            FinanceRules.Round(recognized),
            saved is not null,
            note);
    }

    private static DateTime AsUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}

internal static class OrderMaps
{
    public static async Task<Dictionary<long, string>> MemberNames(IGymDbContext db, IEnumerable<long?> memberIds, CancellationToken cancellationToken)
    {
        var ids = memberIds.Where(item => item is not null).Select(item => item!.Value).Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<long, string>();
        return await db.Members.AsNoTracking()
            .Where(item => ids.Contains(item.Id))
            .ToDictionaryAsync(item => item.Id, item => item.Name, cancellationToken);
    }

    public static async Task<Dictionary<long, decimal>> RefundedByOrder(IGymDbContext db, IEnumerable<long> orderIds, CancellationToken cancellationToken)
    {
        var ids = orderIds.Distinct().ToList();
        if (ids.Count == 0)
            return new Dictionary<long, decimal>();
        var rows = await db.Refunds.AsNoTracking()
            .Where(item => ids.Contains(item.OrderId))
            .Select(item => new { item.OrderId, item.Amount })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(item => item.OrderId).ToDictionary(group => group.Key, group => FinanceRules.Round(group.Sum(item => item.Amount)));
    }

    public static OrderDto ToDto(Order order, IReadOnlyDictionary<long, string> names, decimal refunded) => new(
        order.Id,
        order.OrderNo,
        order.MemberId,
        order.MemberId is long memberId ? names.GetValueOrDefault(memberId) : null,
        order.OrderType,
        order.TotalAmount,
        order.DiscountAmount,
        order.PaidAmount,
        refunded,
        order.Status,
        order.CreatedAt);

    public static async Task<OrderDetailDto> Detail(IGymDbContext db, Order order, CancellationToken cancellationToken)
    {
        var names = await MemberNames(db, [order.MemberId], cancellationToken);
        var refunded = await RefundedByOrder(db, [order.Id], cancellationToken);
        var items = await db.OrderItems.AsNoTracking()
            .Where(item => item.OrderId == order.Id)
            .Select(item => new OrderItemDto(item.Id, item.ItemType, item.ItemId, item.Qty, item.Price, item.Amount))
            .ToListAsync(cancellationToken);
        var payments = await db.Payments.AsNoTracking()
            .Where(item => item.OrderId == order.Id)
            .OrderBy(item => item.CreatedAt)
            .Select(item => new PaymentDto(item.Id, item.Channel, item.Amount, item.TradeNo, item.PaidAt, item.Status))
            .ToListAsync(cancellationToken);
        var refunds = await db.Refunds.AsNoTracking()
            .Where(item => item.OrderId == order.Id)
            .OrderBy(item => item.CreatedAt)
            .Select(item => new RefundDto(item.Id, item.PaymentId, item.Amount, item.Reason, item.Status, item.CreatedAt))
            .ToListAsync(cancellationToken);
        return new OrderDetailDto(ToDto(order, names, refunded.GetValueOrDefault(order.Id)), items, payments, refunds);
    }

    public static string NewNumber(DateTime now)
    {
        var n = System.Security.Cryptography.RandomNumberGenerator.GetInt32(0, 100_000_000);
        return $"O{now:yyyyMMddHHmmss}{n:00000000}";
    }
}
