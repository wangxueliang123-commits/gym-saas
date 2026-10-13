using Gym.Api.Auth;
using Gym.Application.Classes;
using Gym.Shared;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

public sealed record ReasonBody(string? Reason);

[Route("api/v1/admin/course-templates")]
public sealed class CourseTemplatesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.ClassView)]
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCourseTemplatesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.ClassEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCourseTemplateCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));
}

[Route("api/v1/admin/class-schedules")]
public sealed class ClassSchedulesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.ClassView)]
    [HttpGet("coaches")]
    public async Task<IActionResult> Coaches(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCoachesQuery(), cancellationToken));

    [HasPermission(PermissionCodes.ClassView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] long? coachId, [FromQuery] long? roomId, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListClassSchedulesQuery(from, to, coachId, roomId), cancellationToken));

    [HasPermission(PermissionCodes.ClassEdit)]
    [HttpPost("batch")]
    public async Task<IActionResult> Batch([FromBody] BatchClassScheduleCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.ClassEdit)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateClassScheduleCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.ClassEdit)]
    [HttpPut("{id:long}")]
    public async Task<IActionResult> Update(long id, [FromBody] UpdateClassScheduleCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { Id = id }, cancellationToken));

    [HasPermission(PermissionCodes.ClassEdit)]
    [HttpPost("{id:long}/cancel")]
    public async Task<IActionResult> Cancel(long id, [FromBody] ReasonBody? body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CancelClassScheduleCommand(id, body?.Reason), cancellationToken));

    [HasPermission(PermissionCodes.ClassView)]
    [HttpGet("{id:long}/bookings")]
    public async Task<IActionResult> Bookings(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListScheduleBookingsQuery(id), cancellationToken));

    [HasPermission(PermissionCodes.ClassBook)]
    [HttpPost("{id:long}/bookings")]
    public async Task<IActionResult> Book(long id, [FromBody] BookClassCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command with { ScheduleId = id }, cancellationToken));
}

[Route("api/v1/admin/class-bookings")]
public sealed class ClassBookingsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.ClassBook)]
    [HttpPost("{id:long}/checkin")]
    public async Task<IActionResult> Checkin(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CheckinClassBookingCommand(id), cancellationToken));

    [HasPermission(PermissionCodes.ClassBook)]
    [HttpPost("{id:long}/cancel")]
    public async Task<IActionResult> Cancel(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CancelClassBookingCommand(id), cancellationToken));
}

[Route("api/v1/admin/pt-packages")]
public sealed class PtPackagesController : AdminControllerBase
{
    [HasPermission(PermissionCodes.PtView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] long? memberId, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListPtPackagesQuery(memberId), cancellationToken));
}

[Route("api/v1/admin/pt-lessons")]
public sealed class PtLessonsController : AdminControllerBase
{
    [HasPermission(PermissionCodes.PtView)]
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] long? memberId, [FromQuery] long? coachId, [FromQuery] string? status, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListPtLessonsQuery(memberId, coachId, status), cancellationToken));

    [HasPermission(PermissionCodes.PtBook)]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] BookPtLessonCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HasPermission(PermissionCodes.PtComplete)]
    [HttpPost("{id:long}/complete")]
    public async Task<IActionResult> Complete(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CompletePtLessonCommand(id), cancellationToken));

    [HasPermission(PermissionCodes.PtBook)]
    [HttpPost("{id:long}/cancel")]
    public async Task<IActionResult> Cancel(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CancelPtLessonCommand(id), cancellationToken));
}
