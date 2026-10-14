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

public sealed class StubSmsProvider : ISmsProvider
{
    private readonly ILogger<StubSmsProvider> _logger;
    public StubSmsProvider(ILogger<StubSmsProvider> logger) => _logger = logger;

    public Task<string> SendAsync(string phone, string content, CancellationToken cancellationToken = default)
    {
        var reference = $"stub-sms-{Guid.NewGuid():N}";
        _logger.LogInformation("短信接口未接入，已记录发送 {Reference}，目标 {Phone}", reference, PhoneMask.Apply(phone));
        return Task.FromResult(reference);
    }
}

public sealed class StubContractSigner : IContractSigner
{
    private readonly ILogger<StubContractSigner> _logger;
    public StubContractSigner(ILogger<StubContractSigner> logger) => _logger = logger;

    public Task<string> SignAsync(long contractId, string memberName, string content, CancellationToken cancellationToken = default)
    {
        var url = $"stub-esign://{contractId}";
        _logger.LogInformation("电子签未接入，已记录签署 {Url}，会员 {Member}", url, memberName);
        return Task.FromResult(url);
    }
}

public sealed class StubWeChatMessageProvider : IWeChatMessageProvider
{
    private readonly ILogger<StubWeChatMessageProvider> _logger;
    public StubWeChatMessageProvider(ILogger<StubWeChatMessageProvider> logger) => _logger = logger;

    public Task<string> SendAsync(long memberId, string content, CancellationToken cancellationToken = default)
    {
        var reference = $"stub-wechat-{Guid.NewGuid():N}";
        _logger.LogInformation("微信订阅消息未接入，已记录发送 {Reference}，会员 {MemberId}", reference, memberId);
        return Task.FromResult(reference);
    }
}
