using Gym.Api.Auth;
using Gym.Application.Finance;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/desk")]
public sealed class DeskController : AdminControllerBase
{
    [HasPermission(PermissionCodes.MemberView)]
    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string q, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new LookupDeskMemberQuery(q), cancellationToken));

    [HasPermission(PermissionCodes.OrderView)]
    [HttpGet("today")]
    public async Task<IActionResult> Today(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListDeskTodayQuery(), cancellationToken));

    [HasPermission(PermissionCodes.OrderView)]
    [HttpGet("orders/{id:long}/receipt")]
    public async Task<IActionResult> Receipt(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetDeskReceiptQuery(id), cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("times")]
    public async Task<IActionResult> Times([FromBody] DeductTimesCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("balance")]
    public async Task<IActionResult> Balance([FromBody] DeductBalanceCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.OrderRefund)]
    [HttpPost("orders/{id:long}/void")]
    public async Task<IActionResult> Void(long id, [FromBody] VoidDeskOrderCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { OrderId = id }, cancellationToken));
}
