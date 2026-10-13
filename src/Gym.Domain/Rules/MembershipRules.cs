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
