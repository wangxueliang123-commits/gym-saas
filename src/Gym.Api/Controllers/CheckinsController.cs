using Gym.Api.Auth;
using Gym.Application.Checkins;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/checkins")]
public sealed class CheckinsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.CheckinCreate)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CheckinCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.CheckinView)]
    [HttpGet("stats/live")]
    public async Task<IActionResult> Live(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new LiveCheckinStatsQuery(), cancellationToken));

    [HasPermission(PermissionCodes.CheckinView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] long? memberId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        OkEnvelope(await Sender.Send(new ListCheckinsQuery(memberId, page, pageSize), cancellationToken));

    [HasPermission(PermissionCodes.CheckinCreate)]
    [HttpPost("{id:long}/checkout")]
    public async Task<IActionResult> Checkout(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CheckoutCommand(id), cancellationToken));
}

[Route("api/v1/admin/lockers")]
public sealed class LockersController : AdminControllerBase
{
    [HttpGet]
    public IActionResult List() => Todo();

    [HttpPost]
    public IActionResult Create() => Todo();
}

[Route("api/v1/admin/locker-rentals")]
public sealed class LockerRentalsController : AdminControllerBase
{
    [HttpGet]
    public IActionResult List() => Todo();

    [HttpPost]
    public IActionResult Create() => Todo();
}
