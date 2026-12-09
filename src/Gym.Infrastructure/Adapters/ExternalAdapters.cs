using System.Security.Cryptography;
using System.Text;
using Gym.Application.Abstractions;
using Gym.Domain.Events;
using Microsoft.Extensions.Configuration;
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

public sealed class StaffSmsOptions : IStaffSmsOptions
{
    public StaffSmsOptions(bool exposeDebugCode, int minIntervalSeconds, int hourlyCap)
    {
        ExposeDebugCode = exposeDebugCode;
        MinIntervalSeconds = minIntervalSeconds < 1 ? 60 : minIntervalSeconds;
        HourlyCap = hourlyCap < 1 ? 5 : hourlyCap;
    }

    public bool ExposeDebugCode { get; }
    public int MinIntervalSeconds { get; }
    public int HourlyCap { get; }

    public static StaffSmsOptions FromConfiguration(IConfiguration configuration)
    {
        var env = configuration["ASPNETCORE_ENVIRONMENT"]
            ?? Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var configured = configuration["Sms:ExposeDebugCode"];
        var expose = string.IsNullOrWhiteSpace(configured)
            ? env is "Development" or "Testing"
            : bool.TryParse(configured, out var parsed) && parsed;
        var interval = configuration.GetValue("Sms:MinIntervalSeconds", 60);
        var cap = configuration.GetValue("Sms:HourlyCap", 5);
        return new StaffSmsOptions(expose, interval, cap);
    }
}

public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IConfiguration configuration)
    {
        var configured = configuration["Storage:Root"];
        _root = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(AppContext.BaseDirectory, "App_Data", "files")
            : Path.GetFullPath(configured);
        Directory.CreateDirectory(_root);
    }

    public async Task SaveAsync(string relativePath, Stream content, CancellationToken cancellationToken = default)
    {
        var full = Resolve(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var file = new FileStream(full, FileMode.Create, FileAccess.Write, FileShare.None);
        await content.CopyToAsync(file, cancellationToken);
    }

    public async Task<byte[]> ReadAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var full = Resolve(relativePath);
        return await File.ReadAllBytesAsync(full, cancellationToken);
    }

    private string Resolve(string relativePath)
    {
        var combined = Path.GetFullPath(Path.Combine(_root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var root = _root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!combined.StartsWith(root, StringComparison.OrdinalIgnoreCase) && combined != _root)
            throw new InvalidOperationException("文件路径越界");
        return combined;
    }
}

public sealed class HmacNotifySignatureVerifier : INotifySignatureVerifier
{
    private readonly IConfiguration _configuration;
    public HmacNotifySignatureVerifier(IConfiguration configuration) => _configuration = configuration;

    public bool IsConfigured(string channel) => !string.IsNullOrWhiteSpace(Secret(channel));

    public bool Verify(string channel, string body, string? signature)
    {
        var secret = Secret(channel);
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signature))
            return false;
        var expected = Sign(secret, body);
        var actual = signature.Trim();
        var left = Encoding.UTF8.GetBytes(expected);
        var right = Encoding.UTF8.GetBytes(actual);
        return left.Length == right.Length && CryptographicOperations.FixedTimeEquals(left, right);
    }

    public static string Sign(string secret, string body)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
    }

    private string? Secret(string channel) => channel switch
    {
        "wechat" => _configuration["Payments:Wechat:NotifySecret"],
        "alipay" => _configuration["Payments:Alipay:NotifySecret"],
        "esign" => _configuration["Esign:NotifySecret"],
        _ => null
    };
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
