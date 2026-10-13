using FluentAssertions;
using Gym.Domain.Cards;
using Gym.Domain.Rules;
using Gym.Shared;

namespace Gym.Domain.Tests;

public class MembershipRulesTests
{
    [Fact]
    public void Expired_card_is_rejected()
    {
        var card = new MemberCard { Status = Statuses.Active, EndAt = DateTime.UtcNow.AddMinutes(-1), ActivateMode = ActivateModes.Immediate };
        var type = new CardType { Kind = CardKinds.Period, Name = "年卡" };
        var act = () => MembershipRules.EnsureCanCheckin(card, type, DateTime.UtcNow);
        act.Should().Throw<BusinessException>().Which.Code.Should().Be(ErrorCodes.CardExpired);
    }

    [Fact]
    public void Times_card_without_balance_is_rejected()
    {
        var card = new MemberCard { Status = Statuses.Active, RemainTimes = 0, ActivateMode = ActivateModes.Immediate };
        var type = new CardType { Kind = CardKinds.Times, Times = 10, Name = "次卡" };
        var act = () => MembershipRules.EnsureCanCheckin(card, type, DateTime.UtcNow);
        act.Should().Throw<BusinessException>().Which.Code.Should().Be(ErrorCodes.InsufficientTimes);
    }

    [Fact]
    public void First_checkin_card_can_enter_before_activation()
    {
        var card = new MemberCard
        {
            Status = Statuses.Inactive,
            ActivateMode = ActivateModes.FirstCheckin,
            RemainTimes = 5
        };
        var type = new CardType { Kind = CardKinds.Times, Times = 5, Name = "次卡" };
        var act = () => MembershipRules.EnsureCanCheckin(card, type, DateTime.UtcNow);
        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(0, 200)]
    [InlineData(40001, 400)]
    [InlineData(40101, 401)]
    [InlineData(40301, 403)]
    [InlineData(40401, 404)]
    [InlineData(40904, 409)]
    [InlineData(42901, 429)]
    [InlineData(50001, 500)]
    [InlineData(50100, 501)]
    public void Error_code_maps_to_http_status(int code, int status) =>
        ErrorCodes.ToHttpStatus(code).Should().Be(status);

    [Fact]
    public void Phone_is_masked() => PhoneMask.Apply("13800000000").Should().Be("138****0000");

    [Fact]
    public void Unused_times_value_uses_remaining_count()
    {
        var card = new MemberCard { Status = Statuses.Active, RemainTimes = 4 };
        var type = new CardType { Kind = CardKinds.Times, Times = 10, Price = 100 };
        MembershipRules.UnusedValue(card, type, DateTime.UtcNow).Should().Be(40);
    }

    [Fact]
    public void Unactivated_period_card_refunds_full_price()
    {
        var card = new MemberCard { Status = Statuses.Inactive, ActivateMode = ActivateModes.FirstCheckin };
        var type = new CardType { Kind = CardKinds.Period, Price = 365, ValidDays = 365 };
        MembershipRules.UnusedValue(card, type, DateTime.UtcNow).Should().Be(365);
    }

    [Fact]
    public void Leave_over_allowance_is_rejected()
    {
        var type = new CardType { Kind = CardKinds.Period, LeaveDays = 7 };
        var act = () => MembershipRules.EnsureLeaveAllowed(type, 5, 3);
        act.Should().Throw<BusinessException>().Which.Code.Should().Be(ErrorCodes.Conflict);
    }
}
