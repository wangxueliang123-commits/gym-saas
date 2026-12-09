using Gym.Application.Finance;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[ApiExplorerSettings(GroupName = "platform")]
[AllowAnonymous]
[Route("api/v1")]
public sealed class CallbacksController : ApiControllerBase
{
    [HttpPost("pay/notify/wechat")]
    public Task<IActionResult> Wechat(CancellationToken cancellationToken) => Notify("wechat", cancellationToken);

    [HttpPost("pay/notify/alipay")]
    public Task<IActionResult> Alipay(CancellationToken cancellationToken) => Notify("alipay", cancellationToken);

    [HttpPost("esign/notify")]
    public async Task<IActionResult> Esign(CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken);
        var signature = Request.Headers["X-Gym-Signature"].ToString();
        return OkEnvelope(await Sender.Send(new EsignNotifyCommand(body, signature), cancellationToken));
    }

    private async Task<IActionResult> Notify(string channel, CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(Request.Body);
        var body = await reader.ReadToEndAsync(cancellationToken);
        var signature = Request.Headers["X-Gym-Signature"].ToString();
        return OkEnvelope(await Sender.Send(new PaymentNotifyCommand(channel, body, signature), cancellationToken));
    }
}

[Route("api/v1/platform/tenants")]
public sealed class PlatformTenantsController : PlatformControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new Gym.Application.Platform.ListPlatformTenantsQuery(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] Gym.Application.Platform.CreatePlatformTenantCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] Gym.Application.Platform.UpdatePlatformTenantCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HttpPatch("{id:long}/status")]
    public async Task<IActionResult> Status(long id, [FromBody] Gym.Application.Platform.ChangePlatformTenantStatusCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));
}

[Route("api/v1/platform/plans")]
public sealed class PlatformPlansController : PlatformControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new Gym.Application.Platform.ListPlansQuery(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] Gym.Application.Platform.CreatePlanCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/platform/announcements")]
public sealed class PlatformAnnouncementsController : PlatformControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new Gym.Application.Platform.ListAnnouncementsQuery(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] Gym.Application.Platform.CreateAnnouncementCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/platform/tickets")]
public sealed class PlatformTicketsController : PlatformControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new Gym.Application.Platform.ListPlatformTicketsQuery(status), cancellationToken));

    [HttpPatch("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] Gym.Application.Platform.UpdatePlatformTicketCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));
}
