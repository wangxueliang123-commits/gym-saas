using Gym.Api.Auth;
using Gym.Application.Operations;
using Gym.Application.Platform;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/admin/tickets")]
public sealed class SupportTicketsController : AdminControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListSupportTicketsQuery(), cancellationToken));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateSupportTicketCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/card-approvals")]
public sealed class CardApprovalsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.CardView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCardApprovalsQuery(status), cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCardApprovalCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/approve")]
    public async Task<IActionResult> Approve(long id, [FromBody] DecideCardApprovalCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id, Approve = true }, cancellationToken));

    [HasPermission(PermissionCodes.CardEdit)]
    [HttpPost("{id:long}/reject")]
    public async Task<IActionResult> Reject(long id, [FromBody] DecideCardApprovalCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id, Approve = false }, cancellationToken));
}

[Route("api/v1/admin/shifts")]
public sealed class ShiftsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.FinanceView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListShiftsQuery(), cancellationToken));

    [HasPermission(PermissionCodes.FinanceSettle)]
    [HttpPost]
    public async Task<IActionResult> Open([FromBody] OpenShiftCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.FinanceSettle)]
    [HttpPost("{id:long}/close")]
    public async Task<IActionResult> Close(long id, [FromBody] CloseShiftCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));
}

[Route("api/v1/admin/staff-shifts")]
public sealed class StaffShiftsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.StaffView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] long? employeeId, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListStaffShiftsQuery(from, to, employeeId), cancellationToken));

    [HasPermission(PermissionCodes.StaffEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateStaffShiftCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/attendance")]
public sealed class AttendanceController : AdminControllerBase
{
    [HasPermission(PermissionCodes.StaffView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] long? employeeId, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListAttendanceQuery(from, to, employeeId), cancellationToken));

    [HasPermission(PermissionCodes.StaffEdit)]
    [HttpPost("clock-in")]
    public async Task<IActionResult> ClockIn([FromBody] ClockAttendanceCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { CheckOut = false }, cancellationToken));

    [HasPermission(PermissionCodes.StaffEdit)]
    [HttpPost("clock-out")]
    public async Task<IActionResult> ClockOut([FromBody] ClockAttendanceCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { CheckOut = true }, cancellationToken));
}

[Route("api/v1/admin/maintenance")]
public sealed class MaintenanceController : AdminControllerBase
{
    [HasPermission(PermissionCodes.DeviceView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? status, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMaintenanceQuery(status), cancellationToken));

    [HasPermission(PermissionCodes.DeviceEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateMaintenanceCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.DeviceEdit)]
    [HttpPatch("{id:long}/status")]
    public async Task<IActionResult> Status(long id, [FromBody] UpdateMaintenanceCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));
}

[Route("api/v1/admin/class-reviews")]
public sealed class ClassReviewsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.ClassView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] long scheduleId, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListClassReviewsQuery(scheduleId), cancellationToken));

    [HasPermission(PermissionCodes.ClassBook)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateClassReviewCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/members")]
public sealed class MemberRecallController : AdminControllerBase
{
    [HasPermission(PermissionCodes.MemberView)]
    [HttpGet("dormant")]
    public async Task<IActionResult> Dormant([FromQuery] int days = 30, CancellationToken cancellationToken = default) =>
        OkEnvelope(await Sender.Send(new ListDormantMembersQuery(days), cancellationToken));

    [HasPermission(PermissionCodes.MessageSend)]
    [HttpPost("recall")]
    public async Task<IActionResult> Recall([FromBody] RecallMembersCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}
