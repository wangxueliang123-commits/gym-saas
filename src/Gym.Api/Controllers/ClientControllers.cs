using Gym.Application.Clients;
using Gym.Application.Operations;
using Microsoft.AspNetCore.Mvc;

namespace Gym.Api.Controllers;

[Route("api/v1/member")]
public sealed class MemberAppController : MemberAppControllerBase
{
    [HttpGet("stores")]
    public async Task<IActionResult> Stores(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberStoresQuery(), cancellationToken));

    [HttpGet("home")]
    public async Task<IActionResult> Home(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetMemberHomeQuery(), cancellationToken));

    [HttpGet("profile")]
    public async Task<IActionResult> Profile(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetMemberProfileQuery(), cancellationToken));

    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateMemberProfileCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HttpGet("entry-code")]
    public async Task<IActionResult> EntryCode(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetEntryCodeQuery(), cancellationToken));

    [HttpGet("cards")]
    public async Task<IActionResult> Cards(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberCardsForSelfQuery(), cancellationToken));

    [HttpGet("card-types")]
    public async Task<IActionResult> CardTypes(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberCardTypesQuery(), cancellationToken));

    [HttpGet("orders")]
    public async Task<IActionResult> Orders(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberOrdersQuery(), cancellationToken));

    [HttpPost("orders")]
    public async Task<IActionResult> CreateOrder([FromBody] MemberCreateOrderCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HttpPost("orders/{id:long}/wx-pay")]
    public async Task<IActionResult> WxPay(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CreateMemberOrderQuery(id), cancellationToken));

    [HttpGet("class-schedules")]
    public async Task<IActionResult> Schedules([FromQuery] DateTime? from, [FromQuery] DateTime? to, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberSchedulesQuery(from, to), cancellationToken));

    [HttpPost("class-bookings")]
    public async Task<IActionResult> Book([FromBody] MemberBookClassCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HttpPost("class-bookings/{id:long}/cancel")]
    public async Task<IActionResult> CancelBooking(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new MemberCancelBookingCommand(id), cancellationToken));

    [HttpGet("bookings")]
    public async Task<IActionResult> Bookings(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberBookingsQuery(), cancellationToken));

    [HttpGet("coaches")]
    public async Task<IActionResult> Coaches(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberCoachesQuery(), cancellationToken));

    [HttpGet("coaches/{id:long}/slots")]
    public async Task<IActionResult> Slots(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCoachSlotsQuery(id), cancellationToken));

    [HttpPost("pt-lessons")]
    public async Task<IActionResult> BookPt([FromBody] MemberBookPtCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HttpPost("pt-lessons/{id:long}/confirm")]
    public async Task<IActionResult> ConfirmPt(long id, [FromBody] ConfirmPtBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new MemberConfirmPtCommand(id, body.Code), cancellationToken));

    [HttpGet("body-tests")]
    public async Task<IActionResult> BodyTests(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberBodyTestsQuery(), cancellationToken));

    [HttpPost("class-reviews")]
    public async Task<IActionResult> Review([FromBody] CreateClassReviewCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HttpGet("checkins")]
    public async Task<IActionResult> Checkins([FromQuery] int page = 1, [FromQuery] int pageSize = 20, CancellationToken cancellationToken = default) =>
        OkEnvelope(await Sender.Send(new ListMemberCheckinsQuery(page, pageSize), cancellationToken));

    [HttpGet("coupons")]
    public async Task<IActionResult> Coupons([FromQuery] string? status, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberCouponsSelfQuery(status), cancellationToken));

    [HttpGet("points")]
    public async Task<IActionResult> Points(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetMemberPointsQuery(), cancellationToken));

    [HttpGet("contracts")]
    public async Task<IActionResult> Contracts(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListMemberContractsQuery(), cancellationToken));

    [HttpPost("contracts/{id:long}/sign")]
    public async Task<IActionResult> Sign(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new MemberSignContractCommand(id), cancellationToken));
}

public sealed record ConfirmPtBody(string Code);

[Route("api/v1/coach")]
public sealed class CoachAppController : CoachControllerBase
{
    [HttpGet("today")]
    public async Task<IActionResult> Today(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetCoachTodayQuery(), cancellationToken));

    [HttpGet("schedule")]
    public async Task<IActionResult> GetSchedule(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetCoachScheduleQuery(), cancellationToken));

    [HttpPut("schedule")]
    public async Task<IActionResult> UpdateSchedule([FromBody] SaveCoachScheduleCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HttpGet("students")]
    public async Task<IActionResult> Students(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCoachStudentsQuery(), cancellationToken));

    [HttpGet("students/{id:long}")]
    public async Task<IActionResult> Student(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetCoachStudentQuery(id), cancellationToken));

    [HttpPost("pt-lessons/{id:long}/start")]
    public async Task<IActionResult> Start(long id, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CoachStartPtCommand(id), cancellationToken));

    [HttpPost("students/{id:long}/training-records")]
    public async Task<IActionResult> Training(long id, [FromBody] TrainingBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new CreateTrainingRecordCommand(id, body.PtLessonId, body.Content), cancellationToken));

    [HttpGet("performance")]
    public async Task<IActionResult> Performance(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new GetCoachPerformanceQuery(), cancellationToken));

    [HttpGet("leads")]
    public async Task<IActionResult> Leads(CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new ListCoachLeadsQuery(), cancellationToken));

    [HttpPost("leads")]
    public async Task<IActionResult> CreateLead([FromBody] CreateCoachLeadCommand command, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(command, cancellationToken));

    [HttpPost("leads/{id:long}/follow-ups")]
    public async Task<IActionResult> FollowUp(long id, [FromBody] CoachFollowBody body, CancellationToken cancellationToken) =>
        OkEnvelope(await Sender.Send(new AddCoachLeadFollowUpCommand(id, body.Content, body.Method, body.NextFollowAt), cancellationToken));
}

public sealed record TrainingBody(long? PtLessonId, string Content);

public sealed record CoachFollowBody(string Content, string? Method, DateTime? NextFollowAt);
