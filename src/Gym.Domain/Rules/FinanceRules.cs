namespace Gym.Domain.Rules;

public static class FinanceRules
{
    public static decimal Round(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal Unpaid(decimal total, decimal discount, decimal paid)
    {
        var due = Round(total - discount - paid);
        return due < 0 ? 0 : due;
    }

    public static decimal Refundable(decimal paid, decimal refunded)
    {
        var remain = Round(paid - refunded);
        return remain < 0 ? 0 : remain;
    }
}
