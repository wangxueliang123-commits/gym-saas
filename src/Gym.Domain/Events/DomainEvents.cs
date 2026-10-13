namespace Gym.Domain.Events;

public interface IDomainEvent
{
    DateTime OccurredAt { get; }
}

public sealed record CardOpenedEvent(long MemberCardId, long MemberId, long CardTypeId, DateTime OccurredAt) : IDomainEvent;
