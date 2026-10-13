using FluentAssertions;
using Gym.Domain.Rules;

namespace Gym.Domain.Tests;

public class FinanceRulesTests
{
    [Fact]
    public void Unpaid_amount_ignores_what_is_already_collected()
    {
        FinanceRules.Unpaid(100, 10, 40).Should().Be(50);
        FinanceRules.Unpaid(100, 0, 100).Should().Be(0);
        FinanceRules.Unpaid(30, 0, 40).Should().Be(0);
    }

    [Fact]
    public void Refundable_amount_stops_at_zero()
    {
        FinanceRules.Refundable(80, 30).Should().Be(50);
        FinanceRules.Refundable(20, 20).Should().Be(0);
        FinanceRules.Refundable(10, 12).Should().Be(0);
    }
}
