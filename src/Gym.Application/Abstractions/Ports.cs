using Gym.Domain.Events;

namespace Gym.Application.Abstractions;

public interface ITenantContext
{
    long TenantId { get; }
    long StoreId { get; }
    long UserId { get; }
    string Actor { get; }
    bool BypassStoreFilter { get; }
    bool IsAuthenticated { get; }
    string? IpAddress { get; }
    IReadOnlyCollection<string> Permissions { get; }
    IReadOnlyCollection<long> StoreIds { get; }
    bool HasPermission(string permission);
}

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string passwordHash, string password);
}

public interface IPhoneProtector
{
    string Encrypt(string phone);
    string Decrypt(string cipher);
    string Hash(string phone);
}

public interface IIdGenerator
{
    long Next();
}

public sealed record TokenDescriptor(
    long UserId,
    string UserName,
    long TenantId,
    IReadOnlyCollection<string> Roles,
    IReadOnlyCollection<string> Permissions,
    IReadOnlyCollection<long> StoreIds,
    string Actor = "staff");

public sealed record AccessToken(string Token, int ExpiresInSeconds);

public interface ITokenService
{
    AccessToken CreateAccessToken(TokenDescriptor descriptor);
}

public interface ICacheService
{
    Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default);
    Task SetAsync<T>(string key, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default);
    Task RemoveAsync(string key, CancellationToken cancellationToken = default);
    Task<bool> TryAcquireLockAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default);
}

public interface IDeviceAdapter
{
    string Name { get; }
    Task OpenGateAsync(long deviceId, CancellationToken cancellationToken = default);
}

public sealed record OpenGateNotice(long DeviceId, DateTime At);

public interface IDeviceNotifier
{
    Task OpenGateAsync(long deviceId, DateTime at, CancellationToken cancellationToken = default);
    Task SyncFacesAsync(long deviceId, DateTime at, CancellationToken cancellationToken = default);
}

public sealed class NullDeviceNotifier : IDeviceNotifier
{
    public Task OpenGateAsync(long deviceId, DateTime at, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task SyncFacesAsync(long deviceId, DateTime at, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public interface IPaymentGateway
{
    string Channel { get; }
    Task<string> CreateChargeAsync(string orderNo, decimal amount, CancellationToken cancellationToken = default);
}

public interface ISmsProvider
{
    Task<string> SendAsync(string phone, string content, CancellationToken cancellationToken = default);
}

public interface IStaffSmsOptions
{
    bool ExposeDebugCode { get; }
    int MinIntervalSeconds { get; }
    int HourlyCap { get; }
}

public interface IFileStorage
{
    Task SaveAsync(string relativePath, Stream content, CancellationToken cancellationToken = default);
    Task<byte[]> ReadAsync(string relativePath, CancellationToken cancellationToken = default);
}

public interface INotifySignatureVerifier
{
    bool IsConfigured(string channel);
    bool Verify(string channel, string body, string? signature);
}

public interface IWeChatMessageProvider
{
    Task<string> SendAsync(long memberId, string content, CancellationToken cancellationToken = default);
}

public interface IContractSigner
{
    Task<string> SignAsync(long contractId, string memberName, string content, CancellationToken cancellationToken = default);
}

public interface IDomainEventDispatcher
{
    Task PublishAsync(IDomainEvent domainEvent, CancellationToken cancellationToken = default);
}

public sealed record CheckinNotice(long CheckinId, long MemberId, string MemberName, string CardName, DateTime CheckinAt);

public sealed record CardExpiringNotice(long MemberCardId, long MemberId, string MemberName, DateTime? ExpireAt);

public interface ICheckinNotifier
{
    Task CheckinCreatedAsync(long storeId, CheckinNotice notice, CancellationToken cancellationToken = default);
    Task CardExpiringAsync(long storeId, CardExpiringNotice notice, CancellationToken cancellationToken = default);
}

public sealed class NullCheckinNotifier : ICheckinNotifier
{
    public Task CheckinCreatedAsync(long storeId, CheckinNotice notice, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task CardExpiringAsync(long storeId, CardExpiringNotice notice, CancellationToken cancellationToken = default) => Task.CompletedTask;
}

public sealed class SystemTenantContext : ITenantContext
{
    public long TenantId => 0;
    public long StoreId => 0;
    public long UserId => 0;
    public string Actor => "staff";
    public bool BypassStoreFilter => true;
    public bool IsAuthenticated => false;
    public string? IpAddress => null;
    public IReadOnlyCollection<string> Permissions { get; } = Array.Empty<string>();
    public IReadOnlyCollection<long> StoreIds { get; } = Array.Empty<long>();
    public bool HasPermission(string permission) => false;
}
