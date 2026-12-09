using System.Text.Json;

namespace Gym.Desktop.Services;

public sealed record OfflineCheckin(string LocalId, string Method, string Credential, DateTime AttemptedAt);

public sealed class OfflineCheckinStore
{
    private readonly string _path;
    private readonly object _gate = new();

    public OfflineCheckinStore(string path) => _path = path;

    public IReadOnlyList<OfflineCheckin> Load()
    {
        lock (_gate)
        {
            if (!File.Exists(_path))
                return Array.Empty<OfflineCheckin>();
            var json = File.ReadAllText(_path);
            return JsonSerializer.Deserialize<List<OfflineCheckin>>(json) ?? new List<OfflineCheckin>();
        }
    }

    public void Enqueue(OfflineCheckin item)
    {
        lock (_gate)
        {
            var items = LoadUnlocked();
            items.Add(item);
            SaveUnlocked(items);
        }
    }

    public void Save(IReadOnlyList<OfflineCheckin> items)
    {
        lock (_gate)
            SaveUnlocked(items.ToList());
    }

    private List<OfflineCheckin> LoadUnlocked()
    {
        if (!File.Exists(_path))
            return new List<OfflineCheckin>();
        var json = File.ReadAllText(_path);
        return JsonSerializer.Deserialize<List<OfflineCheckin>>(json) ?? new List<OfflineCheckin>();
    }

    private void SaveUnlocked(List<OfflineCheckin> items)
    {
        var directory = Path.GetDirectoryName(_path);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        File.WriteAllText(_path, JsonSerializer.Serialize(items));
    }
}

public static class OfflineCheckinSync
{
    public static async Task<int> PushAsync(OfflineCheckinStore store, Func<OfflineCheckin, CancellationToken, Task> send, CancellationToken cancellationToken = default)
    {
        var pending = store.Load().ToList();
        var left = new List<OfflineCheckin>();
        var synced = 0;
        foreach (var item in pending)
        {
            try
            {
                await send(item, cancellationToken);
                synced++;
            }
            catch (HttpRequestException)
            {
                left.Add(item);
            }
            catch (TaskCanceledException)
            {
                left.Add(item);
            }
        }

        store.Save(left);
        return synced;
    }
}
