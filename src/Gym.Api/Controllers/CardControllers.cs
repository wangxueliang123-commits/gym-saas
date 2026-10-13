using Gym.Api.Auth;
using Gym.Application.Cards;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/card-types")]
public sealed class CardTypesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.CardView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCardTypesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.CardCreate)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCardTypeCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateCardTypeCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPatch("{id:long}/status")]
    public async Task<IActionResult> ChangeStatus(long id, [FromBody] StatusBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ChangeCardTypeStatusCommand(id, body.Status), cancellationToken));
}

public sealed record StatusBody(string Status);

[Route("api/v1/admin/member-cards")]
public sealed class MemberCardsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.CardView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] long? memberId, [FromQuery] string? status, [FromQuery] bool expiringSoon, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberCardsQuery(memberId, status, expiringSoon), cancellationToken));

    [HasPermission(PermissionCodes.CardView)]
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetMemberCardQuery(id), cancellationToken));

    [HasPermission(PermissionCodes.CardOpen)]
    [HttpPost]
    public async Task<IActionResult> Open([FromBody] OpenMemberCardCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/renew")]
    public IActionResult Renew(long id) => Todo();

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/upgrade")]
    public IActionResult Upgrade(long id) => Todo();

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/transfer")]
    public IActionResult Transfer(long id) => Todo();

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/leave")]
    public IActionResult Leave(long id) => Todo();

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/resume")]
    public IActionResult Resume(long id) => Todo();

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/extend")]
    public IActionResult Extend(long id) => Todo();

    [HasPermission(PermissionCodes.CardRefund)]
    [HttpPost("{id:long}/refund/preview")]
    public IActionResult RefundPreview(long id) => Todo();

    [HasPermission(PermissionCodes.CardRefund)]
    [HttpPost("{id:long}/refund")]
    public IActionResult Refund(long id) => Todo();
}
