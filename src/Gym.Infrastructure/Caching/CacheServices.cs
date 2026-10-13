using System.Collections.Concurrent;
using System.Text.Json;
using Gym.Application.Abstractions;
using StackExchange.Redis;

namespace Gym.Infrastructure.Caching;

public sealed class MemoryCacheService : ICacheService
{
    private readonly ConcurrentDictionary<string, (string Json, DateTime? ExpiresAt)> _store = new();

    public Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        if (!_store.TryGetValue(key, out var item) || (item.ExpiresAt is not null && item.ExpiresAt <= DateTime.UtcNow))
        {
            _store.TryRemove(key, out _);
            return Task.FromResult<T?>(default);
        }

        return Task.FromResult(JsonSerializer.Deserialize<T>(item.Json, JsonDefaults.Options));
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        var expires = ttl is null ? (DateTime?)null : DateTime.UtcNow.Add(ttl.Value);
        _store[key] = (JsonSerializer.Serialize(value, JsonDefaults.Options), expires);
        return Task.CompletedTask;
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default)
    {
        _store.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task<bool> TryAcquireLockAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var acquired = false;
        _store.AddOrUpdate(
            "lock:" + key,
            _ =>
            {
                acquired = true;
                return ("1", now.Add(ttl));
            },
            (_, existing) =>
            {
                if (existing.ExpiresAt is not null && existing.ExpiresAt <= now)
                {
                    acquired = true;
                    return ("1", now.Add(ttl));
                }

                return existing;
            });
        return Task.FromResult(acquired);
    }
}

public sealed class RedisCacheService : ICacheService
{
    private readonly Lazy<ConnectionMultiplexer> _connection;

    public RedisCacheService(string connectionString) =>
        _connection = new Lazy<ConnectionMultiplexer>(() => ConnectionMultiplexer.Connect(connectionString));

    private IDatabase Database => _connection.Value.GetDatabase();

    public async Task<T?> GetAsync<T>(string key, CancellationToken cancellationToken = default)
    {
        var value = await Database.StringGetAsync(key);
        if (value.IsNullOrEmpty)
            return default;
        return JsonSerializer.Deserialize<T>(value.ToString(), JsonDefaults.Options);
    }

    public Task SetAsync<T>(string key, T value, TimeSpan? ttl = null, CancellationToken cancellationToken = default)
    {
        var json = JsonSerializer.Serialize(value, JsonDefaults.Options);
        return Database.StringSetAsync(key, json, ttl);
    }

    public Task RemoveAsync(string key, CancellationToken cancellationToken = default) =>
        Database.KeyDeleteAsync(key);

    public async Task<bool> TryAcquireLockAsync(string key, TimeSpan ttl, CancellationToken cancellationToken = default)
    {
        return await Database.StringSetAsync("lock:" + key, "1", ttl, When.NotExists);
    }
}
