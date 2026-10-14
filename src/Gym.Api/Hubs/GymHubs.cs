using Gym.Application.Abstractions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Gym.Api.Hubs;

[Authorize]
public sealed class StoreHub : Hub
{
    public const string CheckinCreated = "checkinCreated";
    public const string BookingChanged = "bookingChanged";
    public const string CardExpiringAlert = "cardExpiringAlert";

    public static string GroupName(long storeId) => $"store:{storeId}";

    public override async Task OnConnectedAsync()
    {
        foreach (var claim in Context.User?.FindAll("store_id") ?? [])
        {
            if (long.TryParse(claim.Value, out var storeId))
                await Groups.AddToGroupAsync(Context.ConnectionId, GroupName(storeId));
        }

        await base.OnConnectedAsync();
    }

    public Task SubscribeStore(long storeId) => Groups.AddToGroupAsync(Context.ConnectionId, GroupName(storeId));
}

[Authorize]
public sealed class DeviceHub : Hub
{
    public const string OpenGate = "openGate";
    public const string SyncFaces = "syncFaces";

    public Task SubscribeDevice(long deviceId) => Groups.AddToGroupAsync(Context.ConnectionId, $"device:{deviceId}");
}

public sealed class SignalRDeviceNotifier : IDeviceNotifier
{
    private readonly IHubContext<DeviceHub> _hub;
    private readonly ILogger<SignalRDeviceNotifier> _logger;

    public SignalRDeviceNotifier(IHubContext<DeviceHub> hub, ILogger<SignalRDeviceNotifier> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public Task OpenGateAsync(long deviceId, DateTime at, CancellationToken cancellationToken = default) =>
        SendAsync(DeviceHub.OpenGate, deviceId, new OpenGateNotice(deviceId, at), cancellationToken);

    public Task SyncFacesAsync(long deviceId, DateTime at, CancellationToken cancellationToken = default) =>
        SendAsync(DeviceHub.SyncFaces, deviceId, new OpenGateNotice(deviceId, at), cancellationToken);

    private async Task SendAsync(string eventName, long deviceId, object payload, CancellationToken cancellationToken)
    {
        try
        {
            await _hub.Clients.Group($"device:{deviceId}").SendAsync(eventName, payload, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SignalR push {Event} failed", eventName);
        }
    }
}

public sealed class SignalRCheckinNotifier : ICheckinNotifier
{
    private readonly IHubContext<StoreHub> _hub;
    private readonly ILogger<SignalRCheckinNotifier> _logger;

    public SignalRCheckinNotifier(IHubContext<StoreHub> hub, ILogger<SignalRCheckinNotifier> logger)
    {
        _hub = hub;
        _logger = logger;
    }

    public Task CheckinCreatedAsync(long storeId, CheckinNotice notice, CancellationToken cancellationToken = default) =>
        SendAsync(StoreHub.CheckinCreated, storeId, notice, cancellationToken);

    public Task CardExpiringAsync(long storeId, CardExpiringNotice notice, CancellationToken cancellationToken = default) =>
        SendAsync(StoreHub.CardExpiringAlert, storeId, notice, cancellationToken);

    private async Task SendAsync(string eventName, long storeId, object payload, CancellationToken cancellationToken)
    {
        try
        {
            await _hub.Clients.Group(StoreHub.GroupName(storeId)).SendAsync(eventName, payload, cancellationToken);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "SignalR push {Event} failed", eventName);
        }
    }
}
