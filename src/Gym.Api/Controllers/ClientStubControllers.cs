using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[ApiExplorerSettings(GroupName = "platform")]
[AllowAnonymous]
[Route("api/v1")]
public sealed class CallbacksController : ApiControllerBase
{
    [HttpPost("pay/notify/wechat")] public IActionResult Wechat() => Todo();
    [HttpPost("pay/notify/alipay")] public IActionResult Alipay() => Todo();
    [HttpPost("esign/notify")] public IActionResult Esign() => Todo();
}

[Route("api/v1/platform/tenants")]
public sealed class PlatformTenantsController : PlatformControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
    [HttpPut("{id:long}")] public IActionResult Update(long id) => Todo();
    [HttpPatch("{id:long}/status")] public IActionResult Status(long id) => Todo();
}

[Route("api/v1/platform/plans")]
public sealed class PlatformPlansController : PlatformControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
}

[Route("api/v1/platform/announcements")]
public sealed class PlatformAnnouncementsController : PlatformControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
}

[Route("api/v1/platform/tickets")]
public sealed class PlatformTicketsController : PlatformControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
}
