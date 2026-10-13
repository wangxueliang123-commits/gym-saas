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
    public async Task<IActionResult> Renew(long id, [FromBody] RenewMemberCardCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/upgrade")]
    public async Task<IActionResult> Upgrade(long id, [FromBody] UpgradeMemberCardCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/transfer")]
    public async Task<IActionResult> Transfer(long id, [FromBody] TransferMemberCardCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/leave")]
    public async Task<IActionResult> Leave(long id, [FromBody] LeaveMemberCardCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/resume")]
    public async Task<IActionResult> Resume(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ResumeMemberCardCommand(id), cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/extend")]
    public async Task<IActionResult> Extend(long id, [FromBody] ExtendMemberCardCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.CardRefund)]
    [HttpPost("{id:long}/refund/preview")]
    public async Task<IActionResult> RefundPreview(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new RefundPreviewQuery(id), cancellationToken));

    [HasPermission(PermissionCodes.CardRefund)]
    [HttpPost("{id:long}/refund")]
    public async Task<IActionResult> Refund(long id, [FromBody] RefundMemberCardCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));
}
