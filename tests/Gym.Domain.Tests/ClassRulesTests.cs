using FluentAssertions;
using Gym.Domain.Rules;
using Gym.Shared;

namespace Gym.Domain.Tests;

public class ClassRulesTests
{
    private static readonly DateTime Start = new(2026, 10, 14, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Cancel_inside_two_hours_is_late()
    {
        ClassRules.IsLateCancel(Start, Start.AddHours(-2)).Should().BeFalse();
        ClassRules.IsLateCancel(Start, Start.AddHours(-2).AddSeconds(1)).Should().BeTrue();
    }

    [Fact]
    public void Checkin_window_runs_from_thirty_minutes_before_until_the_end()
    {
        var end = Start.AddHours(1);
        ClassRules.CanCheckin(Start, end, Start.AddMinutes(-30)).Should().BeTrue();
        ClassRules.CanCheckin(Start, end, Start.AddMinutes(-31)).Should().BeFalse();
        ClassRules.CanCheckin(Start, end, end).Should().BeTrue();
        ClassRules.CanCheckin(Start, end, end.AddSeconds(1)).Should().BeFalse();
    }

    [Fact]
    public void Full_class_waits_and_zero_capacity_is_not_bookable()
    {
        ClassRules.NextBookingStatus(2, 1).Should().Be(ClassRules.Booked);
        ClassRules.NextBookingStatus(1, 1).Should().Be(ClassRules.Waitlist);
        var act = () => ClassRules.NextBookingStatus(0, 0);
        act.Should().Throw<BusinessException>().Which.Code.Should().Be(ErrorCodes.ClassFull);
    }

    [Fact]
    public void Only_booked_and_checked_in_occupy_a_seat()
    {
        ClassRules.OccupiesSeat(ClassRules.Booked).Should().BeTrue();
        ClassRules.OccupiesSeat(ClassRules.CheckedIn).Should().BeTrue();
        ClassRules.OccupiesSeat(ClassRules.Waitlist).Should().BeFalse();
        ClassRules.OccupiesSeat(ClassRules.NoShow).Should().BeFalse();
        ClassRules.UnitAmount(100, 4).Should().Be(25);
    }
}
