using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/course-templates")]
public sealed class CourseTemplatesController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
}

[Route("api/v1/admin/class-schedules")]
public sealed class ClassSchedulesController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
    [HttpPost("batch")] public IActionResult Batch() => Todo();
    [HttpPut("{id:long}")] public IActionResult Update(long id) => Todo();
    [HttpPost("{id:long}/cancel")] public IActionResult Cancel(long id) => Todo();
    [HttpGet("{id:long}/bookings")] public IActionResult Bookings(long id) => Todo();
    [HttpPost("{id:long}/bookings")] public IActionResult Book(long id) => Todo();
}

[Route("api/v1/admin/class-bookings")]
public sealed class ClassBookingsController : AdminControllerBase
{
    [HttpPost("{id:long}/checkin")] public IActionResult Checkin(long id) => Todo();
    [HttpPost("{id:long}/cancel")] public IActionResult Cancel(long id) => Todo();
}

[Route("api/v1/admin/pt-packages")]
public sealed class PtPackagesController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
}

[Route("api/v1/admin/pt-lessons")]
public sealed class PtLessonsController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
    [HttpPost("{id:long}/complete")] public IActionResult Complete(long id) => Todo();
    [HttpPost("{id:long}/cancel")] public IActionResult Cancel(long id) => Todo();
}

[Route("api/v1/admin/leads")]
public sealed class LeadsController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
    [HttpGet("funnel")] public IActionResult Funnel() => Todo();
    [HttpPut("{id:long}")] public IActionResult Update(long id) => Todo();
    [HttpPost("{id:long}/assign")] public IActionResult Assign(long id) => Todo();
    [HttpPost("{id:long}/follow-ups")] public IActionResult FollowUp(long id) => Todo();
    [HttpPost("{id:long}/convert")] public IActionResult Convert(long id) => Todo();
}

[Route("api/v1/admin/coupons")]
public sealed class CouponsController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
    [HttpPost("{id:long}/issue")] public IActionResult Issue(long id) => Todo();
}

[Route("api/v1/admin/campaigns")]
public sealed class CampaignsController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
    [HttpPatch("{id:long}/status")] public IActionResult Status(long id) => Todo();
}

[Route("api/v1/admin/messages")]
public sealed class MessagesController : AdminControllerBase
{
    [HttpPost("broadcast")] public IActionResult Broadcast() => Todo();
}

[Route("api/v1/admin/points")]
public sealed class PointsController : AdminControllerBase
{
    [HttpGet("ledgers")] public IActionResult Ledgers() => Todo();
}

[Route("api/v1/admin/orders")]
public sealed class OrdersController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpGet("{id:long}")] public IActionResult Get(long id) => Todo();
    [HttpPost("{id:long}/pay")] public IActionResult Pay(long id) => Todo();
    [HttpPost("{id:long}/refunds")] public IActionResult Refund(long id) => Todo();
}

[Route("api/v1/admin/pos")]
public sealed class PosController : AdminControllerBase
{
    [HttpPost("checkout")] public IActionResult Checkout() => Todo();
}

[Route("api/v1/admin/settlements")]
public sealed class SettlementsController : AdminControllerBase
{
    [HttpGet("daily")] public IActionResult Daily() => Todo();
    [HttpPost("daily")] public IActionResult SubmitDaily() => Todo();
}

[Route("api/v1/admin/finance")]
public sealed class FinanceController : AdminControllerBase
{
    [HttpGet("revenue")] public IActionResult Revenue() => Todo();
    [HttpGet("deferred-revenue")] public IActionResult Deferred() => Todo();
}

[Route("api/v1/admin/employees")]
public sealed class EmployeesController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
    [HttpPut("{id:long}")] public IActionResult Update(long id) => Todo();
}

[Route("api/v1/admin/roles")]
public sealed class RolesController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
    [HttpPut("{id:long}/permissions")] public IActionResult Permissions(long id) => Todo();
}

[Route("api/v1/admin/commission-rules")]
public sealed class CommissionRulesController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
}

[Route("api/v1/admin/commissions")]
public sealed class CommissionsController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
}

[Route("api/v1/admin/payrolls")]
public sealed class PayrollsController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost("generate")] public IActionResult Generate() => Todo();
}

[Route("api/v1/admin/products")]
public sealed class ProductsController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
}

[Route("api/v1/admin/stock")]
public sealed class StockController : AdminControllerBase
{
    [HttpPost("in")] public IActionResult In() => Todo();
    [HttpPost("out")] public IActionResult Out() => Todo();
    [HttpPost("check")] public IActionResult Check() => Todo();
}

[Route("api/v1/admin/venues")]
public sealed class VenuesController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
}

[Route("api/v1/admin/venue-bookings")]
public sealed class VenueBookingsController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
}

[Route("api/v1/admin/devices")]
public sealed class DevicesController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
    [HttpPost("{id:long}/open")] public IActionResult Open(long id) => Todo();
}

[Route("api/v1/admin/contract-templates")]
public sealed class ContractTemplatesController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
    [HttpPost] public IActionResult Create() => Todo();
}

[Route("api/v1/admin/contracts")]
public sealed class ContractsController : AdminControllerBase
{
    [HttpPost] public IActionResult Create() => Todo();
    [HttpGet("{id:long}")] public IActionResult Get(long id) => Todo();
}

[Route("api/v1/admin/reports")]
public sealed class ReportsController : AdminControllerBase
{
    [HttpGet("dashboard")] public IActionResult Dashboard() => Todo();
    [HttpGet("members")] public IActionResult Members() => Todo();
    [HttpGet("checkins")] public IActionResult Checkins() => Todo();
    [HttpGet("classes")] public IActionResult Classes() => Todo();
    [HttpGet("sales")] public IActionResult Sales() => Todo();
    [HttpGet("stores")] public IActionResult Stores() => Todo();
}

[Route("api/v1/admin/settings")]
public sealed class SettingsController : AdminControllerBase
{
    [HttpGet("store")] public IActionResult GetStore() => Todo();
    [HttpPut("store")] public IActionResult UpdateStore() => Todo();
    [HttpGet("rules")] public IActionResult GetRules() => Todo();
    [HttpPut("rules")] public IActionResult UpdateRules() => Todo();
}

[Route("api/v1/admin/audit-logs")]
public sealed class AuditLogsController : AdminControllerBase
{
    [HttpGet] public IActionResult List() => Todo();
}

[Route("api/v1/admin/files")]
public sealed class FilesController : AdminControllerBase
{
    [HttpPost("upload-token")] public IActionResult UploadToken() => Todo();
}
