using Gym.Api.Auth;
using Gym.Application.Finance;
using Gym.Application.Sales;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/leads")]
public sealed class LeadsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.SalesView)]
    [HttpGet("funnel")]
    public async Task<IActionResult> Funnel(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new LeadFunnelQuery(), cancellationToken));

    [HasPermission(PermissionCodes.SalesView)]
    [HttpGet("owners")]
    public async Task<IActionResult> Owners(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListSalesOwnersQuery(), cancellationToken));

    [HasPermission(PermissionCodes.SalesView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? keyword, [FromQuery] string? stage, [FromQuery] long? ownerId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        OkEnvelope(await Sender.Send(new ListLeadsQuery(keyword, stage, ownerId, page, pageSize), cancellationToken));

    [HasPermission(PermissionCodes.SalesEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateLeadCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.SalesView)]
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetLeadQuery(id), cancellationToken));

    [HasPermission(PermissionCodes.SalesEdit)]
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateLeadCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.SalesEdit)]
    [HttpPost("{id:long}/assign")]
    public async Task<IActionResult> Assign(long id, [FromBody] AssignLeadCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.SalesEdit)]
    [HttpPost("{id:long}/follow-ups")]
    public async Task<IActionResult> FollowUp(long id, [FromBody] AddLeadFollowUpCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.SalesEdit)]
    [HttpPost("{id:long}/convert")]
    public async Task<IActionResult> Convert(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ConvertLeadCommand(id), cancellationToken));
}

[Route("api/v1/admin/orders")]
public sealed class OrdersController : AdminControllerBase
{
    [HasPermission(PermissionCodes.OrderView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? keyword, [FromQuery] string? status, [FromQuery] string? orderType, [FromQuery] long? memberId, [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        OkEnvelope(await Sender.Send(new ListOrdersQuery(keyword, status, orderType, memberId, from, to, page, pageSize), cancellationToken));

    [HasPermission(PermissionCodes.OrderView)]
    [HttpGet("{id:long}")]
    public async Task<IActionResult> Get(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetOrderQuery(id), cancellationToken));

    [HasPermission(PermissionCodes.OrderPay)]
    [HttpPost("{id:long}/pay")]
    public async Task<IActionResult> Pay(long id, [FromBody] PayOrderCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.OrderRefund)]
    [HttpPost("{id:long}/refunds")]
    public async Task<IActionResult> Refund(long id, [FromBody] RefundOrderCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));
}

[Route("api/v1/admin/pos")]
public sealed class PosController : AdminControllerBase
{
    [HasPermission(PermissionCodes.OrderPay)]
    [HttpPost("checkout")]
    public async Task<IActionResult> Checkout([FromBody] PosCheckoutCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/settlements")]
public sealed class SettlementsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.FinanceView)]
    [HttpGet("daily")]
    public async Task<IActionResult> Daily([FromQuery] DateTime? date, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new DailySettlementQuery(date), cancellationToken));

    [HasPermission(PermissionCodes.FinanceSettle)]
    [HttpPost("daily")]
    public async Task<IActionResult> SubmitDaily([FromBody] SubmitDailySettlementCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/finance")]
public sealed class FinanceController : AdminControllerBase
{
    [HasPermission(PermissionCodes.FinanceView)]
    [HttpGet("revenue")]
    public async Task<IActionResult> Revenue([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new RevenueReportQuery(from, to), cancellationToken));

    [HasPermission(PermissionCodes.FinanceView)]
    [HttpGet("deferred-revenue")]
    public async Task<IActionResult> Deferred(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new DeferredRevenueQuery(), cancellationToken));
}

[Route("api/v1/admin/invoices")]
public sealed class InvoicesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.FinanceView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, [FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        OkEnvelope(await Sender.Send(new ListInvoicesQuery(status, page, pageSize), cancellationToken));

    [HasPermission(PermissionCodes.FinanceView)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateInvoiceCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.FinanceSettle)]
    [HttpPatch("{id:long}/status")]
    public async Task<IActionResult> Status(long id, [FromBody] UpdateInvoiceStatusCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));
}
