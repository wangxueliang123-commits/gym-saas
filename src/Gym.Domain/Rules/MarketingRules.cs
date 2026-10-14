namespace Gym.Domain.Rules;

public static class MarketingRules
{
    public static decimal Discount(string type, decimal value, decimal threshold, decimal amount)
    {
        if (amount < threshold)
            throw new BusinessException(ErrorCodes.ValidationFailed, "未达到优惠券使用门槛");

        decimal discount = type switch
        {
            CouponTypes.Discount => FinanceRules.Round(amount * value / 100m),
            CouponTypes.Cash => FinanceRules.Round(value),
            _ => throw new BusinessException(ErrorCodes.ValidationFailed, "优惠券类型无效")
        };
        if (discount <= 0)
            throw new BusinessException(ErrorCodes.ValidationFailed, "优惠金额无效");
        return discount > amount ? amount : discount;
    }

    public static int PointsForPayment(decimal paid) => paid <= 0 ? 0 : (int)decimal.Floor(paid);
}
