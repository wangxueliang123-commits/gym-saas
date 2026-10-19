using Gym.Api.Auth;
using Gym.Api.Http;
using Gym.Application.Operations;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/lockers")]
public sealed class LockersController : AdminControllerBase
{
    [HasPermission(PermissionCodes.LockerView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListLockersQuery(), cancellationToken));

    [HasPermission(PermissionCodes.LockerEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateLockerCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.LockerEdit)]
    [HttpPost("assign")]
    public async Task<IActionResult> Assign([FromBody] AssignLockerCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/locker-rentals")]
public sealed class LockerRentalsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.LockerView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] long? lockerId, [FromQuery] long? memberId, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListLockerRentalsQuery(lockerId, memberId), cancellationToken));

    [HasPermission(PermissionCodes.LockerEdit)]
    [HttpPost]
    public async Task<IActionResult> Rent([FromBody] RentLockerCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.LockerEdit)]
    [HttpPost("{id:long}/release")]
    public async Task<IActionResult> Release(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ReleaseLockerCommand(id), cancellationToken));
}

[Route("api/v1/admin/venues")]
public sealed class VenuesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.VenueView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListVenuesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.VenueBook)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateVenueCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/venue-bookings")]
public sealed class VenueBookingsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.VenueView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] long? venueId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListVenueBookingsQuery(venueId, from, to), cancellationToken));

    [HasPermission(PermissionCodes.VenueBook)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateVenueBookingCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.VenueBook)]
    [HttpPost("{id:long}/cancel")]
    public async Task<IActionResult> Cancel(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CancelVenueBookingCommand(id), cancellationToken));
}

[Route("api/v1/admin/devices")]
public sealed class DevicesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.DeviceView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListDevicesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.DeviceEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateDeviceCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.DeviceEdit)]
    [HttpPost("{id:long}/open")]
    public async Task<IActionResult> Open(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new OpenDeviceCommand(id), cancellationToken));

    [HasPermission(PermissionCodes.DeviceEdit)]
    [HttpPost("{id:long}/sync-faces")]
    public async Task<IActionResult> SyncFaces(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new SyncDeviceFacesCommand(id), cancellationToken));
}

[Route("api/v1/admin/products")]
public sealed class ProductsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.ProductView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] bool? lowStock, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListProductsQuery(lowStock), cancellationToken));

    [HasPermission(PermissionCodes.ProductEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateProductCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/stock")]
public sealed class StockController : AdminControllerBase
{
    [HasPermission(PermissionCodes.ProductEdit)]
    [HttpPost("in")]
    public async Task<IActionResult> In([FromBody] StockInCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.ProductEdit)]
    [HttpPost("out")]
    public async Task<IActionResult> Out([FromBody] StockOutCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.ProductEdit)]
    [HttpPost("check")]
    public async Task<IActionResult> Check([FromBody] StockCheckCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/device")]
public sealed class DeviceApiController : DeviceControllerBase
{
    [HttpPost("heartbeat")]
    public async Task<IActionResult> Heartbeat(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new DeviceHeartbeatCommand(DeviceId), cancellationToken));

    [HttpPost("verify")]
    public async Task<IActionResult> Verify([FromBody] DeviceCredential body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new DeviceVerifyCommand(DeviceId, body.Method, body.Credential), cancellationToken));

    [HttpPost("events")]
    public async Task<IActionResult> Events([FromBody] DeviceEventBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new DeviceEventCommand(DeviceId, body.Direction, body.Method, body.Credential, body.CheckinId), cancellationToken));

    [HttpGet("faces/sync")]
    public async Task<IActionResult> SyncFaces([FromQuery] DateTime? since, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new FaceSyncQuery(since), cancellationToken));

    private long DeviceId => HttpContext.Items[DeviceSignatureMiddleware.DeviceIdItem] is long id ? id : 0;
}

public sealed record DeviceCredential(string Method, string Credential);

public sealed record DeviceEventBody(string Direction, string? Method, string? Credential, long? CheckinId);
