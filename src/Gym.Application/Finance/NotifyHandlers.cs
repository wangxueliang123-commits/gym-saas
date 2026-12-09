using System.Globalization;
using System.Text.Json;
using Gym.Application.Abstractions;
using Gym.Domain.Finance;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Gym.Application.Finance;

public record NotifyResult(bool Accepted, bool Duplicate, bool Applied, string Message);

public record PaymentNotifyCommand(string Channel, string Body, string? Signature) : IRequest<NotifyResult>;

public record EsignNotifyCommand(string Body, string? Signature) : IRequest<NotifyResult>;

public sealed class PaymentNotifyHandler : IRequestHandler<PaymentNotifyCommand, NotifyResult>
{
    private readonly IGymDbContext _db;
    private readonly INotifySignatureVerifier _verifier;
    private readonly TimeProvider _time;

    public PaymentNotifyHandler(IGymDbContext db, INotifySignatureVerifier verifier, TimeProvider time)
    {
        _db = db;
        _verifier = verifier;
        _time = time;
    }

    public async Task<NotifyResult> Handle(PaymentNotifyCommand request, CancellationToken cancellationToken)
    {
        if (!_verifier.IsConfigured(request.Channel))
            throw new BusinessException(ErrorCodes.NotImplemented, "支付回调未配置商户密钥，未接入真实支付渠道");
        if (!_verifier.Verify(request.Channel, request.Body ?? "", request.Signature))
            throw new BusinessException(ErrorCodes.Unauthorized, "回调验签失败");

        var notice = Parse(request.Body);
        var existing = await _db.PaymentNotices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Channel == request.Channel && item.EventId == notice.EventId && !item.IsDeleted, cancellationToken);
        if (existing is not null)
            return new NotifyResult(true, true, existing.Applied, existing.Message);

        var (applied, message) = await Apply(request.Channel, notice, cancellationToken);
        _db.PaymentNotices.Add(new PaymentNotice
        {
            Channel = request.Channel,
            EventId = notice.EventId,
            OrderNo = notice.OrderNo,
            TradeNo = notice.TradeNo,
            Applied = applied,
            Message = message
        });
        await _db.SaveChangesAsync(cancellationToken);
        return new NotifyResult(true, false, applied, message);
    }

    private async Task<(bool Applied, string Message)> Apply(string channel, NotifyPayload notice, CancellationToken cancellationToken)
    {
        if (!string.Equals(notice.Status, "paid", StringComparison.OrdinalIgnoreCase))
            return (false, "已忽略非支付成功通知");
        var order = await _db.Orders.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.OrderNo == notice.OrderNo && !item.IsDeleted, cancellationToken);
        if (order is null)
            return (false, "订单不存在");
        if (notice.Amount != order.TotalAmount - order.DiscountAmount && notice.Amount != order.TotalAmount)
            return (false, "金额与订单不一致");
        if (order.Status == Statuses.Paid)
            return (true, "订单已支付");

        var now = _time.GetUtcNow().UtcDateTime;
        order.Status = Statuses.Paid;
        order.PaidAmount = notice.Amount;
        _db.Payments.Add(new Payment
        {
            TenantId = order.TenantId,
            StoreId = order.StoreId,
            OrderId = order.Id,
            Channel = channel,
            Amount = notice.Amount,
            TradeNo = notice.TradeNo,
            PaidAt = now,
            Status = Statuses.Paid
        });
        return (true, "已记录支付结果");
    }

    private static NotifyPayload Parse(string? body)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
            var root = doc.RootElement;
            var eventId = ReadString(root, "eventId");
            if (string.IsNullOrWhiteSpace(eventId))
                throw new BusinessException(ErrorCodes.ValidationFailed, "缺少事件编号");
            return new NotifyPayload(eventId, ReadString(root, "orderNo"), ReadString(root, "tradeNo"), ReadAmount(root), ReadString(root, "status"), ReadLong(root, "contractId"));
        }
        catch (JsonException)
        {
            throw new BusinessException(ErrorCodes.ValidationFailed, "回调报文不是 JSON");
        }
    }

    internal static string? ReadString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
            return null;
        return value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null
        };
    }

    internal static decimal ReadAmount(JsonElement root)
    {
        if (!root.TryGetProperty("amount", out var value))
            return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var amount))
            return amount;
        if (value.ValueKind == JsonValueKind.String && decimal.TryParse(value.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out amount))
            return amount;
        return 0;
    }

    internal static long ReadLong(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value))
            return 0;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var id))
            return id;
        if (value.ValueKind == JsonValueKind.String && long.TryParse(value.GetString(), out id))
            return id;
        return 0;
    }

    internal sealed record NotifyPayload(string EventId, string? OrderNo, string? TradeNo, decimal Amount, string? Status, long ContractId);
}

public sealed class EsignNotifyHandler : IRequestHandler<EsignNotifyCommand, NotifyResult>
{
    private readonly IGymDbContext _db;
    private readonly INotifySignatureVerifier _verifier;
    private readonly TimeProvider _time;

    public EsignNotifyHandler(IGymDbContext db, INotifySignatureVerifier verifier, TimeProvider time)
    {
        _db = db;
        _verifier = verifier;
        _time = time;
    }

    public async Task<NotifyResult> Handle(EsignNotifyCommand request, CancellationToken cancellationToken)
    {
        if (!_verifier.IsConfigured("esign"))
            throw new BusinessException(ErrorCodes.NotImplemented, "电子签回调未配置商户密钥，未接入真实电子签");
        if (!_verifier.Verify("esign", request.Body ?? "", request.Signature))
            throw new BusinessException(ErrorCodes.Unauthorized, "回调验签失败");

        NotifyPayload notice;
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(request.Body) ? "{}" : request.Body);
            var root = doc.RootElement;
            var eventId = PaymentNotifyHandler.ReadString(root, "eventId");
            if (string.IsNullOrWhiteSpace(eventId))
                throw new BusinessException(ErrorCodes.ValidationFailed, "缺少事件编号");
            notice = new NotifyPayload(eventId, null, null, 0, PaymentNotifyHandler.ReadString(root, "status"), PaymentNotifyHandler.ReadLong(root, "contractId"));
        }
        catch (JsonException)
        {
            throw new BusinessException(ErrorCodes.ValidationFailed, "回调报文不是 JSON");
        }

        var existing = await _db.PaymentNotices.IgnoreQueryFilters()
            .FirstOrDefaultAsync(item => item.Channel == "esign" && item.EventId == notice.EventId && !item.IsDeleted, cancellationToken);
        if (existing is not null)
            return new NotifyResult(true, true, existing.Applied, existing.Message);

        var applied = false;
        var message = "已忽略非签署完成通知";
        if (string.Equals(notice.Status, "signed", StringComparison.OrdinalIgnoreCase))
        {
            var contract = await _db.Contracts.IgnoreQueryFilters()
                .FirstOrDefaultAsync(item => item.Id == notice.ContractId && !item.IsDeleted, cancellationToken);
            if (contract is null)
                message = "合同不存在";
            else if (contract.Status == "signed")
            {
                applied = true;
                message = "合同已签署";
            }
            else
            {
                contract.Status = "signed";
                contract.SignedAt ??= _time.GetUtcNow().UtcDateTime;
                applied = true;
                message = "已记录签署结果";
            }
        }

        _db.PaymentNotices.Add(new PaymentNotice
        {
            Channel = "esign",
            EventId = notice.EventId,
            Applied = applied,
            Message = message
        });
        await _db.SaveChangesAsync(cancellationToken);
        return new NotifyResult(true, false, applied, message);
    }

    private sealed record NotifyPayload(string EventId, string? OrderNo, string? TradeNo, decimal Amount, string? Status, long ContractId);
}
