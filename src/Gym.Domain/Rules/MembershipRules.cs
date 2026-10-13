using System.Text.Json;
using Gym.Domain.Cards;
using Gym.Shared;

namespace Gym.Domain.Rules;

public static class MembershipRules
{
    public static void EnsureCanCheckin(MemberCard card, CardType cardType, DateTime utcNow)
    {
        if (card.Status is Statuses.Refunded or Statuses.Frozen)
            throw new BusinessException(ErrorCodes.Conflict, "会员卡当前状态不可入场");

        var pendingActivation = card.Status == Statuses.Inactive
            && card.ActivateMode == ActivateModes.FirstCheckin;

        if (card.Status == Statuses.Inactive && !pendingActivation)
            throw new BusinessException(ErrorCodes.Conflict, "会员卡尚未启用");

        if (!pendingActivation && (card.Status == Statuses.Expired || (card.EndAt is not null && card.EndAt < utcNow)))
            throw new BusinessException(ErrorCodes.CardExpired, "卡已过期");

        if (cardType.Kind is CardKinds.Times or CardKinds.PersonalTraining && (card.RemainTimes ?? 0) <= 0)
            throw new BusinessException(ErrorCodes.InsufficientTimes, "剩余次数不足");

        if (!pendingActivation && card.Status is not (Statuses.Active or Statuses.Inactive))
        {
            if (cardType.Kind is CardKinds.Times or CardKinds.PersonalTraining)
                throw new BusinessException(ErrorCodes.InsufficientTimes, "剩余次数不足");
            throw new BusinessException(ErrorCodes.Conflict, "会员卡当前状态不可入场");
        }

        EnsureWithinTimeRule(cardType.TimeRule, utcNow);
    }

    public static decimal UnusedValue(MemberCard card, CardType type, DateTime utcNow)
    {
        if (card.Status == Statuses.Refunded)
            return 0;

        return type.Kind switch
        {
            CardKinds.Times or CardKinds.PersonalTraining when type.Times is > 0 =>
                Round(type.Price * (card.RemainTimes ?? 0) / type.Times.Value),
            CardKinds.StoredValue => Round(card.Balance),
            CardKinds.Period => PeriodUnused(card, type, utcNow),
            _ => 0
        };
    }

    public static void EnsureLeaveAllowed(CardType type, int usedDays, int requestedDays)
    {
        if (type.Kind is not (CardKinds.Period or CardKinds.Times))
            throw new BusinessException(ErrorCodes.Conflict, "该卡种不支持请假");
        if (requestedDays <= 0)
            throw new BusinessException(ErrorCodes.ValidationFailed, "请假天数必须大于 0");
        if (type.LeaveDays <= 0 || usedDays + requestedDays > type.LeaveDays)
            throw new BusinessException(ErrorCodes.Conflict, "请假天数超出卡种额度");
    }

    private static decimal PeriodUnused(MemberCard card, CardType type, DateTime utcNow)
    {
        if (type.Price <= 0)
            return 0;
        if (card.Status == Statuses.Inactive && card.StartAt is null)
            return Round(type.Price);
        if (type.ValidDays <= 0 || card.EndAt is null)
            return card.EndAt is null || card.EndAt > utcNow ? Round(type.Price) : 0;
        if (card.EndAt <= utcNow)
            return 0;

        var start = card.StartAt ?? card.EndAt.Value.AddDays(-type.ValidDays);
        var elapsed = (decimal)(utcNow - start).TotalDays;
        if (elapsed < 0)
            elapsed = 0;
        var remainDays = type.ValidDays - elapsed;
        if (remainDays < 0)
            remainDays = 0;
        if (remainDays > type.ValidDays)
            remainDays = type.ValidDays;
        return Round(type.Price * remainDays / type.ValidDays);
    }

    private static decimal Round(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static void EnsureWithinTimeRule(string? timeRuleJson, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(timeRuleJson))
            return;

        try
        {
            using var doc = JsonDocument.Parse(timeRuleJson);
            if (!doc.RootElement.TryGetProperty("start", out var startEl)
                || !doc.RootElement.TryGetProperty("end", out var endEl))
                return;
            if (!TimeOnly.TryParse(startEl.GetString(), out var start)
                || !TimeOnly.TryParse(endEl.GetString(), out var end))
                return;

            var now = TimeOnly.FromDateTime(AppClock.ToChina(utcNow));
            var inside = start <= end
                ? now >= start && now <= end
                : now >= start || now <= end;
            if (!inside)
                throw new BusinessException(ErrorCodes.Conflict, "当前不在可用时段");
        }
        catch (BusinessException)
        {
            throw;
        }
        catch (JsonException)
        {
        }
    }
}
