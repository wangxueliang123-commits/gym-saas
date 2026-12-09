using System.Security.Cryptography;
using System.Text.Json;
using FluentValidation;
using Gym.Application.Abstractions;
using Gym.Domain.Cards;
using Gym.Domain.Finance;
using Gym.Domain.Rules;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Cards;

public record CardActionResult(long? OrderId, long MemberCardId, string PayStatus, decimal Amount);

public record RefundPreviewDto(decimal Amount, decimal Recognized, decimal CardPrice, string Kind, string Status);

public record RenewMemberCardCommand(long Id, List<PaymentInput> Payments) : IRequest<CardActionResult>;

public record UpgradeMemberCardCommand(long Id, long CardTypeId, List<PaymentInput>? Payments) : IRequest<CardActionResult>;

public record TransferMemberCardCommand(long Id, long TargetMemberId) : IRequest<MemberCardDto>;

public record LeaveMemberCardCommand(long Id, DateTime? StartAt, int Days) : IRequest<MemberCardDto>;

public record ResumeMemberCardCommand(long Id) : IRequest<MemberCardDto>;

public record ExtendMemberCardCommand(long Id, int Days, string? Reason) : IRequest<MemberCardDto>;

public record RefundPreviewQuery(long Id) : IRequest<RefundPreviewDto>;

public record RefundMemberCardCommand(long Id, string? Reason) : IRequest<RefundPreviewDto>;

public sealed class RenewMemberCardCommandValidator : AbstractValidator<RenewMemberCardCommand>
{
    public RenewMemberCardCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Payments).NotEmpty().WithMessage("请填写支付明细");
        RuleForEach(x => x.Payments).ChildRules(payment =>
        {
            payment.RuleFor(x => x.Channel).Must(channel => PayChannels.All.Contains(channel)).WithMessage("支付渠道无效");
            payment.RuleFor(x => x.Amount).GreaterThan(0).WithMessage("支付金额必须大于 0");
        });
    }
}

public sealed class UpgradeMemberCardCommandValidator : AbstractValidator<UpgradeMemberCardCommand>
{
    public UpgradeMemberCardCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.CardTypeId).GreaterThan(0);
        RuleForEach(x => x.Payments).ChildRules(payment =>
        {
            payment.RuleFor(x => x.Channel).Must(channel => PayChannels.All.Contains(channel)).WithMessage("支付渠道无效");
            payment.RuleFor(x => x.Amount).GreaterThan(0).WithMessage("支付金额必须大于 0");
        });
    }
}

public sealed class TransferMemberCardCommandValidator : AbstractValidator<TransferMemberCardCommand>
{
    public TransferMemberCardCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.TargetMemberId).GreaterThan(0);
    }
}

public sealed class LeaveMemberCardCommandValidator : AbstractValidator<LeaveMemberCardCommand>
{
    public LeaveMemberCardCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Days).InclusiveBetween(1, 365).WithMessage("请假天数须在 1 到 365 之间");
    }
}

public sealed class ExtendMemberCardCommandValidator : AbstractValidator<ExtendMemberCardCommand>
{
    public ExtendMemberCardCommandValidator()
    {
        RuleFor(x => x.Id).GreaterThan(0);
        RuleFor(x => x.Days).InclusiveBetween(1, 3650).WithMessage("延期天数无效");
    }
}

public sealed class RenewMemberCardHandler : IRequestHandler<RenewMemberCardCommand, CardActionResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public RenewMemberCardHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<CardActionResult> Handle(RenewMemberCardCommand request, CancellationToken cancellationToken)
    {
        var (card, type) = await CardOps.LoadAsync(_db, request.Id, cancellationToken);
        CardOps.EnsureOperable(card);
        if (card.Status == Statuses.Frozen)
            throw new BusinessException(ErrorCodes.Conflict, "请先结束请假再续卡");
        var paid = request.Payments.Sum(item => item.Amount);
        if (paid != type.Price)
            throw new BusinessException(ErrorCodes.ValidationFailed, "支付金额与卡种售价不一致");

        var now = _time.GetUtcNow().UtcDateTime;
        var before = CardOps.Snap(card);
        ApplyRenewal(card, type, now);
        if (type.Kind == CardKinds.PersonalTraining)
            await PtPackageSync.AddLessonsAsync(_db, _tenant, card, type.Times ?? 0, cancellationToken);
        var order = CardOps.CreatePaidOrder(_db, _tenant, card.MemberId, type, paid, request.Payments, now, "card_renew");
        CardOps.WriteOp(_db, _tenant, card, "renew", paid, before, now);
        await _db.SaveChangesAsync(cancellationToken);
        return new CardActionResult(order.Id, card.Id, Statuses.Paid, paid);
    }

    internal static void ApplyRenewal(MemberCard card, CardType type, DateTime now)
    {
        if (type.Kind is CardKinds.Times or CardKinds.PersonalTraining)
            card.RemainTimes = (card.RemainTimes ?? 0) + (type.Times ?? 0);
        if (type.Kind == CardKinds.StoredValue)
            card.Balance += type.Price;
        if (type.ValidDays > 0)
        {
            var baseAt = card.EndAt is not null && card.EndAt > now ? card.EndAt.Value : now;
            card.EndAt = baseAt.AddDays(type.ValidDays);
            card.StartAt ??= now;
        }

        card.Status = Statuses.Active;
    }
}

public sealed class UpgradeMemberCardHandler : IRequestHandler<UpgradeMemberCardCommand, CardActionResult>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public UpgradeMemberCardHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<CardActionResult> Handle(UpgradeMemberCardCommand request, CancellationToken cancellationToken)
    {
        var (card, type) = await CardOps.LoadAsync(_db, request.Id, cancellationToken);
        CardOps.EnsureOperable(card);
        if (card.Status == Statuses.Frozen)
            throw new BusinessException(ErrorCodes.Conflict, "请先结束请假再升级");
        if (request.CardTypeId == card.CardTypeId)
            throw new BusinessException(ErrorCodes.ValidationFailed, "请选择其他卡种");
        var target = await _db.CardTypes.FirstOrDefaultAsync(item => item.Id == request.CardTypeId && item.Status == Statuses.Active, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.CardTypeNotFound, "卡种不存在或已下架");

        var now = _time.GetUtcNow().UtcDateTime;
        var credit = MembershipRules.UnusedValue(card, type, now);
        var due = target.Price - credit;
        if (due < 0)
            due = 0;
        due = Math.Round(due, 2, MidpointRounding.AwayFromZero);
        var paid = request.Payments?.Sum(item => item.Amount) ?? 0;
        if (paid != due)
            throw new BusinessException(ErrorCodes.ValidationFailed, "支付金额与升级差价不一致");

        var before = CardOps.Snap(card);
        card.CardTypeId = target.Id;
        card.RemainTimes = target.Kind is CardKinds.Times or CardKinds.PersonalTraining ? target.Times : null;
        card.Balance = target.Kind == CardKinds.StoredValue ? target.Price : 0;
        card.StartAt = now;
        card.EndAt = target.ValidDays > 0 ? now.AddDays(target.ValidDays) : null;
        card.Status = Statuses.Active;
        card.ActivateMode = ActivateModes.Immediate;
        if (target.Kind == CardKinds.PersonalTraining)
            await PtPackageSync.ResetAsync(_db, _tenant, card, target.Times ?? 0, cancellationToken);
        else if (type.Kind == CardKinds.PersonalTraining)
            await PtPackageSync.ClearRemainAsync(_db, card.Id, cancellationToken);

        Order? order = null;
        if (due > 0)
            order = CardOps.CreatePaidOrder(_db, _tenant, card.MemberId, target, due, request.Payments!, now, "card_upgrade");
        CardOps.WriteOp(_db, _tenant, card, "upgrade", due, before, now);
        await _db.SaveChangesAsync(cancellationToken);
        return new CardActionResult(order?.Id, card.Id, due > 0 ? Statuses.Paid : "none", due);
    }
}

public sealed class TransferMemberCardHandler : IRequestHandler<TransferMemberCardCommand, MemberCardDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public TransferMemberCardHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<MemberCardDto> Handle(TransferMemberCardCommand request, CancellationToken cancellationToken)
    {
        var (card, type) = await CardOps.LoadAsync(_db, request.Id, cancellationToken);
        CardOps.EnsureOperable(card);
        if (request.TargetMemberId == card.MemberId)
            throw new BusinessException(ErrorCodes.ValidationFailed, "不能转让给持卡人本人");
        var target = await _db.Members.FirstOrDefaultAsync(item => item.Id == request.TargetMemberId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberNotFound, "接收会员不存在");
        var before = CardOps.Snap(card);
        card.MemberId = target.Id;
        if (type.Kind == CardKinds.PersonalTraining)
        {
            var packages = await _db.PtPackages.Where(item => item.MemberCardId == card.Id).ToListAsync(cancellationToken);
            foreach (var package in packages)
                package.MemberId = target.Id;
        }
        CardOps.WriteOp(_db, _tenant, card, "transfer", 0, before, _time.GetUtcNow().UtcDateTime);
        await _db.SaveChangesAsync(cancellationToken);
        return CardTypeMapper.ToCardDto(card, type.Name, type.Kind);
    }
}

public sealed class LeaveMemberCardHandler : IRequestHandler<LeaveMemberCardCommand, MemberCardDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public LeaveMemberCardHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<MemberCardDto> Handle(LeaveMemberCardCommand request, CancellationToken cancellationToken)
    {
        var (card, type) = await CardOps.LoadAsync(_db, request.Id, cancellationToken);
        CardOps.EnsureOperable(card);
        if (card.Status == Statuses.Frozen)
            throw new BusinessException(ErrorCodes.Conflict, "会员卡已在请假中");
        if (card.Status != Statuses.Active || card.EndAt is null)
            throw new BusinessException(ErrorCodes.Conflict, "只有已开卡且有到期日的卡可以请假");

        var used = await _db.CardLeaves.Where(item => item.MemberCardId == card.Id && item.Status != Statuses.Disabled)
            .SumAsync(item => (int?)item.Days, cancellationToken) ?? 0;
        MembershipRules.EnsureLeaveAllowed(type, used, request.Days);

        var start = request.StartAt ?? _time.GetUtcNow().UtcDateTime;
        var before = CardOps.Snap(card);
        card.Status = Statuses.Frozen;
        card.EndAt = card.EndAt.Value.AddDays(request.Days);
        _db.CardLeaves.Add(new CardLeave
        {
            TenantId = card.TenantId,
            StoreId = card.StoreId,
            MemberCardId = card.Id,
            StartAt = start,
            EndAt = start.AddDays(request.Days),
            Days = request.Days,
            Status = Statuses.Active,
            CreatedBy = _tenant.UserId
        });
        CardOps.WriteOp(_db, _tenant, card, "leave", 0, before, _time.GetUtcNow().UtcDateTime);
        await _db.SaveChangesAsync(cancellationToken);
        return CardTypeMapper.ToCardDto(card, type.Name, type.Kind);
    }
}

public sealed class ResumeMemberCardHandler : IRequestHandler<ResumeMemberCardCommand, MemberCardDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public ResumeMemberCardHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<MemberCardDto> Handle(ResumeMemberCardCommand request, CancellationToken cancellationToken)
    {
        var (card, type) = await CardOps.LoadAsync(_db, request.Id, cancellationToken);
        if (card.Status != Statuses.Frozen)
            throw new BusinessException(ErrorCodes.Conflict, "会员卡不在请假中");
        var leave = await _db.CardLeaves.Where(item => item.MemberCardId == card.Id && item.Status == Statuses.Active)
            .OrderByDescending(item => item.StartAt)
            .FirstOrDefaultAsync(cancellationToken)
            ?? throw new BusinessException(ErrorCodes.Conflict, "找不到请假记录");

        var now = _time.GetUtcNow().UtcDateTime;
        var unused = (int)Math.Floor((leave.EndAt - now).TotalDays);
        if (unused < 0)
            unused = 0;
        var before = CardOps.Snap(card);
        if (card.EndAt is not null && unused > 0)
            card.EndAt = card.EndAt.Value.AddDays(-unused);
        leave.Status = Statuses.Ended;
        leave.EndAt = now;
        card.Status = Statuses.Active;
        CardOps.WriteOp(_db, _tenant, card, "resume", 0, before, now);
        await _db.SaveChangesAsync(cancellationToken);
        return CardTypeMapper.ToCardDto(card, type.Name, type.Kind);
    }
}

public sealed class ExtendMemberCardHandler : IRequestHandler<ExtendMemberCardCommand, MemberCardDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public ExtendMemberCardHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<MemberCardDto> Handle(ExtendMemberCardCommand request, CancellationToken cancellationToken)
    {
        var (card, type) = await CardOps.LoadAsync(_db, request.Id, cancellationToken);
        CardOps.EnsureOperable(card);
        var now = _time.GetUtcNow().UtcDateTime;
        var before = CardOps.Snap(card);
        var baseAt = card.EndAt is not null && card.EndAt > now ? card.EndAt.Value : now;
        card.EndAt = baseAt.AddDays(request.Days);
        card.StartAt ??= now;
        if (card.Status is Statuses.Expired or Statuses.Inactive)
            card.Status = Statuses.Active;
        CardOps.WriteOp(_db, _tenant, card, "extend", 0, before, now);
        await _db.SaveChangesAsync(cancellationToken);
        return CardTypeMapper.ToCardDto(card, type.Name, type.Kind);
    }
}

public sealed class RefundPreviewHandler : IRequestHandler<RefundPreviewQuery, RefundPreviewDto>
{
    private readonly IGymDbContext _db;
    private readonly TimeProvider _time;

    public RefundPreviewHandler(IGymDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<RefundPreviewDto> Handle(RefundPreviewQuery request, CancellationToken cancellationToken)
    {
        var (card, type) = await CardOps.LoadAsync(_db, request.Id, cancellationToken);
        var recognized = (await _db.RevenueRecognitions.Where(item => item.MemberCardId == card.Id).Select(item => item.Amount).ToListAsync(cancellationToken)).Sum();
        var amount = MembershipRules.UnusedValue(card, type, _time.GetUtcNow().UtcDateTime);
        return new RefundPreviewDto(amount, recognized, type.Price, type.Kind, card.Status);
    }
}

public sealed class RefundMemberCardHandler : IRequestHandler<RefundMemberCardCommand, RefundPreviewDto>
{
    private readonly IGymDbContext _db;
    private readonly ITenantContext _tenant;
    private readonly TimeProvider _time;

    public RefundMemberCardHandler(IGymDbContext db, ITenantContext tenant, TimeProvider time)
    {
        _db = db;
        _tenant = tenant;
        _time = time;
    }

    public async Task<RefundPreviewDto> Handle(RefundMemberCardCommand request, CancellationToken cancellationToken)
    {
        var (card, type) = await CardOps.LoadAsync(_db, request.Id, cancellationToken);
        CardOps.EnsureOperable(card);
        var now = _time.GetUtcNow().UtcDateTime;
        var amount = MembershipRules.UnusedValue(card, type, now);
        var recognized = (await _db.RevenueRecognitions.Where(item => item.MemberCardId == card.Id).Select(item => item.Amount).ToListAsync(cancellationToken)).Sum();
        var order = await _db.Orders.Where(item => item.MemberId == card.MemberId && item.OrderType.StartsWith("card"))
            .OrderByDescending(item => item.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        var before = CardOps.Snap(card);
        card.Status = Statuses.Refunded;
        card.RemainTimes = card.RemainTimes is null ? null : 0;
        card.Balance = 0;
        if (type.Kind == CardKinds.PersonalTraining)
            await PtPackageSync.ClearRemainAsync(_db, card.Id, cancellationToken);
        _db.Refunds.Add(new Refund
        {
            TenantId = card.TenantId,
            StoreId = card.StoreId,
            OrderId = order?.Id ?? 0,
            Amount = amount,
            Reason = request.Reason,
            Status = Statuses.Refunded,
            CreatedBy = _tenant.UserId
        });
        if (order is not null && amount >= order.PaidAmount)
            order.Status = Statuses.Refunded;
        CardOps.WriteOp(_db, _tenant, card, "refund", amount, before, now);
        await _db.SaveChangesAsync(cancellationToken);
        return new RefundPreviewDto(amount, recognized, type.Price, type.Kind, card.Status);
    }
}

internal static class CardOps
{
    public static async Task<(MemberCard Card, CardType Type)> LoadAsync(IGymDbContext db, long id, CancellationToken cancellationToken)
    {
        var card = await db.MemberCards.FirstOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.MemberCardNotFound, "会员卡不存在");
        var type = await db.CardTypes.FirstOrDefaultAsync(item => item.Id == card.CardTypeId, cancellationToken)
            ?? throw new BusinessException(ErrorCodes.CardTypeNotFound, "卡种不存在");
        return (card, type);
    }

    public static void EnsureOperable(MemberCard card)
    {
        if (card.Status == Statuses.Refunded)
            throw new BusinessException(ErrorCodes.Conflict, "会员卡已退卡");
    }

    public static string Snap(MemberCard card) => JsonSerializer.Serialize(new
    {
        card.Status,
        card.RemainTimes,
        card.Balance,
        card.StartAt,
        card.EndAt,
        card.MemberId,
        card.CardTypeId
    }, JsonDefaults.Options);

    public static void WriteOp(IGymDbContext db, ITenantContext tenant, MemberCard card, string opType, decimal amount, string before, DateTime now)
    {
        db.CardOperations.Add(new CardOperation
        {
            TenantId = card.TenantId,
            StoreId = card.StoreId,
            MemberCardId = card.Id,
            OpType = opType,
            Amount = amount,
            Before = before,
            After = Snap(card),
            OperatorId = tenant.UserId,
            CreatedBy = tenant.UserId,
            CreatedAt = now
        });
    }

    public static Order CreatePaidOrder(
        IGymDbContext db,
        ITenantContext tenant,
        long memberId,
        CardType type,
        decimal paid,
        List<PaymentInput> payments,
        DateTime now,
        string orderType)
    {
        var order = new Order
        {
            TenantId = tenant.TenantId,
            StoreId = tenant.StoreId,
            OrderNo = NewNumber("O", now),
            MemberId = memberId,
            OrderType = orderType,
            TotalAmount = paid,
            PaidAmount = paid,
            Status = Statuses.Paid,
            CreatedBy = tenant.UserId
        };
        order.Items.Add(new OrderItem
        {
            TenantId = tenant.TenantId,
            StoreId = tenant.StoreId,
            ItemType = "card",
            ItemId = type.Id,
            Qty = 1,
            Price = type.Price,
            Amount = paid,
            CreatedBy = tenant.UserId
        });
        foreach (var payment in payments)
        {
            order.Payments.Add(new Payment
            {
                TenantId = tenant.TenantId,
                StoreId = tenant.StoreId,
                Channel = payment.Channel,
                Amount = payment.Amount,
                PaidAt = now,
                Status = Statuses.Paid,
                CreatedBy = tenant.UserId
            });
        }

        db.Orders.Add(order);
        return order;
    }

    private static string NewNumber(string prefix, DateTime now)
    {
        var n = RandomNumberGenerator.GetInt32(0, 100_000_000);
        return $"{prefix}{now:yyyyMMddHHmmss}{n:00000000}";
    }
}
