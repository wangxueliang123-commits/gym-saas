using Gym.Application.Abstractions;
using Gym.Domain.Events;
using Microsoft.Extensions.Logging;

namespace Gym.Infrastructure.Adapters;

public sealed class LoggingDomainEventDispatcher : IDomainEventDispatcher
{
    private readonly ILogger<LoggingDomainEventDispatcher> _logger;
    public LoggingDomainEventDispatcher(ILogger<LoggingDomainEventDispatcher> logger) => _logger = logger;

    public Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Domain event {Event}", domainEvent.GetType().Name);
        return Task.CompletedTask;
    }
}

public sealed class NullDeviceAdapter : IDeviceAdapter
{
    public string Name => "null";
    public Task OpenGateAsync(long deviceId, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public sealed class NullPaymentGateway : IPaymentGateway
{
    public string Channel => "none";
    public Task<string> CreateChargeAsync(string orderNo, decimal amount, CancellationToken cancellationToken = default) =>
        Task.FromResult($"stub-{orderNo}");
}
