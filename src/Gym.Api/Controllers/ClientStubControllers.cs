using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/member")]
public sealed class MemberAppController : MemberAppControllerBase
{
    [HttpGet("stores")] public IActionResult Stores() => Todo();
    [HttpGet("home")] public IActionResult Home() => Todo();
    [HttpGet("profile")] public IActionResult Profile() => Todo();
    [HttpPut("profile")] public IActionResult UpdateProfile() => Todo();
    [HttpGet("entry-code")] public IActionResult EntryCode() => Todo();
    [HttpGet("cards")] public IActionResult Cards() => Todo();
    [HttpGet("card-types")] public IActionResult CardTypes() => Todo();
    [HttpPost("orders")] public IActionResult CreateOrder() => Todo();
    [HttpPost("orders/{id:long}/wx-pay")] public IActionResult WxPay(long id) => Todo();
    [HttpGet("class-schedules")] public IActionResult Schedules() => Todo();
    [HttpPost("class-bookings")] public IActionResult Book() => Todo();
    [HttpPost("class-bookings/{id:long}/cancel")] public IActionResult CancelBooking(long id) => Todo();
    [HttpGet("bookings")] public IActionResult Bookings() => Todo();
    [HttpGet("coaches")] public IActionResult Coaches() => Todo();
    [HttpGet("coaches/{id:long}/slots")] public IActionResult Slots(long id) => Todo();
    [HttpPost("pt-lessons")] public IActionResult BookPt() => Todo();
    [HttpPost("pt-lessons/{id:long}/confirm")] public IActionResult ConfirmPt(long id) => Todo();
    [HttpGet("body-tests")] public IActionResult BodyTests() => Todo();
    [HttpGet("checkins")] public IActionResult Checkins() => Todo();
    [HttpGet("coupons")] public IActionResult Coupons() => Todo();
    [HttpGet("points")] public IActionResult Points() => Todo();
    [HttpPost("contracts/{id:long}/sign")] public IActionResult Sign(long id) => Todo();
}

[Route("api/v1/coach")]
public sealed class CoachAppController : CoachControllerBase
{
    [HttpGet("today")] public IActionResult Today() => Todo();
    [HttpGet("schedule")] public IActionResult GetSchedule() => Todo();
    [HttpPut("schedule")] public IActionResult UpdateSchedule() => Todo();
    [HttpGet("students")] public IActionResult Students() => Todo();
    [HttpGet("students/{id:long}")] public IActionResult Student(long id) => Todo();
    [HttpPost("pt-lessons/{id:long}/start")] public IActionResult Start(long id) => Todo();
    [HttpPost("students/{id:long}/training-records")] public IActionResult Training(long id) => Todo();
    [HttpGet("performance")] public IActionResult Performance() => Todo();
    [HttpGet("leads")] public IActionResult Leads() => Todo();
    [HttpPost("leads")] public IActionResult CreateLead() => Todo();
    [HttpPost("leads/{id:long}/follow-ups")] public IActionResult FollowUp(long id) => Todo();
}

[Route("api/v1/device")]
public sealed class DeviceApiController : DeviceControllerBase
{
    [HttpPost("heartbeat")] public IActionResult Heartbeat() => Todo();
    [HttpPost("verify")] public IActionResult Verify() => Todo();
    [HttpPost("events")] public IActionResult Events() => Todo();
    [HttpGet("faces/sync")] public IActionResult SyncFaces() => Todo();
}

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
