using Gym.Api.Auth;
using Gym.Application.Marketing;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/coupons")]
public sealed class CouponsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.CouponView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCouponsQuery(), cancellationToken));

    [HasPermission(PermissionCodes.CouponIssue)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCouponCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.CouponIssue)]
    [HttpPost("{id:long}/issue")]
    public async Task<IActionResult> Issue(long id, [FromBody] IssueCouponBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new IssueCouponCommand(id, body.MemberIds, body.MemberStatus), cancellationToken));
}

[Route("api/v1/admin/member-coupons")]
public sealed class MemberCouponsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.CouponView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] long memberId, [FromQuery] string? status, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberCouponsQuery(memberId, status), cancellationToken));
}

[Route("api/v1/admin/campaigns")]
public sealed class CampaignsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.CampaignView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCampaignsQuery(), cancellationToken));

    [HasPermission(PermissionCodes.CampaignEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCampaignCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.CampaignEdit)]
    [HttpPatch("{id:long}/status")]
    public async Task<IActionResult> Status(long id, [FromBody] CampaignStatusBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ChangeCampaignStatusCommand(id, body.Status), cancellationToken));

    [HasPermission(PermissionCodes.CampaignEdit)]
    [HttpPost("{id:long}/referrals")]
    public async Task<IActionResult> Refer(long id, [FromBody] ReferralBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ClaimReferralCommand(id, body.ReferrerId, body.InviteeId), cancellationToken));
}

[Route("api/v1/admin/points")]
public sealed class PointsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.PointView)]
    [HttpGet("ledgers")]
    public async Task<IActionResult> Ledgers([FromQuery] long? memberId, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListPointLedgersQuery(memberId), cancellationToken));

    [HasPermission(PermissionCodes.PointAdjust)]
    [HttpPost("adjust")]
    public async Task<IActionResult> Adjust([FromBody] AdjustPointsCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/message-templates")]
public sealed class MessageTemplatesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.MessageView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMessageTemplatesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.MessageSend)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMessageTemplateCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/message-sends")]
public sealed class MessageSendsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.MessageView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMessageSendsQuery(), cancellationToken));
}

[Route("api/v1/admin/messages")]
public sealed class MessagesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.MessageSend)]
    [HttpPost("broadcast")]
    public async Task<IActionResult> Broadcast([FromBody] BroadcastBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new BroadcastMessageCommand(body.TemplateId, body.MemberIds), cancellationToken));
}

public sealed record IssueCouponBody(List<long>? MemberIds, string? MemberStatus);

public sealed record CampaignStatusBody(string Status);

public sealed record ReferralBody(long ReferrerId, long InviteeId);

public sealed record BroadcastBody(long TemplateId, List<long> MemberIds);
