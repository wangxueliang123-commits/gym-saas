using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Gym.Api.Tests;

public class ClassPtBatchTests : IClassFixture<GymApiFactory>
{
    private readonly HttpClient _client;

    public ClassPtBatchTests(GymApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Group_classes_and_private_coaching_cover_the_second_batch()
    {
        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        var storeId = ReadLong((await ReadData(me)).GetProperty("stores")[0].GetProperty("id"));

        var viewer = await Login("viewer01", "Passw0rd!");
        var denied = await Send(viewer.GetProperty("accessToken").GetString(), storeId, HttpMethod.Get, "/api/v1/admin/course-templates");
        denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadCode(denied)).Should().Be(40303);

        var template = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/course-templates", new
        {
            name = "燃脂操",
            duration = 60,
            capacity = 20,
            level = "初级"
        });
        var templateId = ReadLong((await ReadData(template)).GetProperty("id"));

        var coaches = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/class-schedules/coaches");
        var coachRows = (await ReadData(coaches)).EnumerateArray().ToArray();
        coachRows.Should().Contain(item => item.GetProperty("name").GetString() == "教练李明" && item.GetProperty("position").GetString() == "教练");
        var coachId = ReadLong(coachRows.Single(item => item.GetProperty("position").GetString() == "教练").GetProperty("id"));

        var tomorrow = DateTime.UtcNow.AddDays(1);
        var schedule = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-schedules", new
        {
            courseTemplateId = templateId,
            coachId,
            startAt = tomorrow,
            capacity = 1
        });
        var scheduleBody = await ReadData(schedule);
        scheduleBody.GetProperty("templateName").GetString().Should().Be("燃脂操");
        scheduleBody.GetProperty("coachName").GetString().Should().Be("教练李明");
        var scheduleId = ReadLong(scheduleBody.GetProperty("id"));
        var listed = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/class-schedules");
        var listedItem = (await ReadData(listed)).EnumerateArray().Single(item => ReadLong(item.GetProperty("id")) == scheduleId);
        listedItem.GetProperty("templateName").GetString().Should().Be("燃脂操");
        listedItem.GetProperty("coachName").GetString().Should().Be("教练李明");

        var closed = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-schedules", new
        {
            courseTemplateId = templateId,
            startAt = tomorrow.AddHours(2),
            capacity = 0
        });
        var closedId = ReadLong((await ReadData(closed)).GetProperty("id"));

        var first = await CreateMember(token, storeId, "团课甲", "13700003001");
        var second = await CreateMember(token, storeId, "团课乙", "13700003002");
        var checker = await CreateMember(token, storeId, "签到会员", "13700003003");
        var noShow = await CreateMember(token, storeId, "爽约会员", "13700003004");
        var trainee = await CreateMember(token, storeId, "私教学员", "13700003005");

        var timesTypeId = await CreateCardType(token, storeId, "两次卡", "times", 100m, 2, 60);
        var firstCard = await OpenCard(token, storeId, first, timesTypeId, 100m, "class-open-1");
        var secondCard = await OpenCard(token, storeId, second, timesTypeId, 100m, "class-open-2");
        var checkCard = await OpenCard(token, storeId, checker, timesTypeId, 100m, "class-open-3");
        var noShowCard = await OpenCard(token, storeId, noShow, timesTypeId, 100m, "class-open-4");

        var booked = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/class-schedules/{scheduleId}/bookings", new { memberId = first });
        var bookedBody = await ReadData(booked);
        bookedBody.GetProperty("status").GetString().Should().Be("booked");
        var bookedId = ReadLong(bookedBody.GetProperty("id"));
        (await Remain(token, storeId, firstCard)).Should().Be(1);

        var duplicate = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/class-schedules/{scheduleId}/bookings", new { memberId = first });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(duplicate)).Should().Be(40900);

        var waiting = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/class-schedules/{scheduleId}/bookings", new { memberId = second });
        var waitingBody = await ReadData(waiting);
        waitingBody.GetProperty("status").GetString().Should().Be("waitlist");
        var waitingId = ReadLong(waitingBody.GetProperty("id"));
        (await Remain(token, storeId, secondCard)).Should().Be(2);

        var full = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/class-schedules/{closedId}/bookings", new { memberId = first });
        full.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(full)).Should().Be(40901);

        var released = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/class-bookings/{bookedId}/cancel");
        (await ReadData(released)).GetProperty("status").GetString().Should().Be("cancelled");
        (await Remain(token, storeId, firstCard)).Should().Be(2);
        var promoted = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/class-schedules/{scheduleId}/bookings");
        var promotedBody = await ReadData(promoted);
        promotedBody.GetProperty("items").EnumerateArray().Single(item => ReadLong(item.GetProperty("id")) == waitingId).GetProperty("status").GetString().Should().Be("booked");
        promotedBody.GetProperty("schedule").GetProperty("bookedCount").GetInt32().Should().Be(1);
        (await Remain(token, storeId, secondCard)).Should().Be(1);

        var soon = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-schedules", new
        {
            courseTemplateId = templateId,
            coachId,
            startAt = DateTime.UtcNow.AddMinutes(10),
            capacity = 1
        });
        var soonId = ReadLong((await ReadData(soon)).GetProperty("id"));
        var soonBooking = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/class-schedules/{soonId}/bookings", new { memberId = checker });
        var soonBookingId = ReadLong((await ReadData(soonBooking)).GetProperty("id"));
        var checkedIn = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/class-bookings/{soonBookingId}/checkin");
        (await ReadData(checkedIn)).GetProperty("status").GetString().Should().Be("checked_in");
        (await Remain(token, storeId, checkCard)).Should().Be(1);

        var late = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-schedules", new
        {
            courseTemplateId = templateId,
            startAt = DateTime.UtcNow.AddMinutes(20),
            capacity = 2
        });
        var lateId = ReadLong((await ReadData(late)).GetProperty("id"));
        var lateBooking = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/class-schedules/{lateId}/bookings", new { memberId = noShow });
        var missed = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/class-bookings/{ReadLong((await ReadData(lateBooking)).GetProperty("id"))}/cancel");
        (await ReadData(missed)).GetProperty("status").GetString().Should().Be("noshow");
        (await Remain(token, storeId, noShowCard)).Should().Be(1);

        var from = DateTime.UtcNow.Date.AddDays(1).ToString("yyyy-MM-dd");
        var to = DateTime.UtcNow.Date.AddDays(3).ToString("yyyy-MM-dd");
        var batch = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-schedules/batch", new
        {
            courseTemplateId = templateId,
            coachId,
            from,
            to,
            time = "19:00",
            weekdays = new[] { 1, 2, 3, 4, 5, 6, 7 }
        });
        (await ReadData(batch)).GetArrayLength().Should().BeGreaterThan(1);

        var ptTypeId = await CreateCardType(token, storeId, "私教四次", "pt", 400m, 4, 90);
        var ptCard = await OpenCard(token, storeId, trainee, ptTypeId, 400m, "pt-open-1");
        var periodTypeId = await CreateCardType(token, storeId, "私教会员月卡", "period", 200m, null, 30);
        await OpenCard(token, storeId, trainee, periodTypeId, 200m, "pt-period-1");

        var packages = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/pt-packages?memberId={trainee}");
        var package = (await ReadData(packages))[0];
        package.GetProperty("remainLessons").GetInt32().Should().Be(4);
        package.GetProperty("totalLessons").GetInt32().Should().Be(4);
        package.GetProperty("consumed").GetInt32().Should().Be(0);
        var packageId = ReadLong(package.GetProperty("id"));

        var classForTrainee = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-schedules", new
        {
            courseTemplateId = templateId,
            startAt = DateTime.UtcNow.AddDays(2),
            capacity = 8
        });
        var classForTraineeId = ReadLong((await ReadData(classForTrainee)).GetProperty("id"));
        var classBooking = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/class-schedules/{classForTraineeId}/bookings", new { memberId = trainee });
        (await ReadData(classBooking)).GetProperty("status").GetString().Should().Be("booked");
        (await Remain(token, storeId, ptCard)).Should().Be(4);

        var lesson = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pt-lessons", new
        {
            ptPackageId = packageId,
            coachId,
            startAt = DateTime.UtcNow.AddDays(1),
            note = "肩背"
        });
        var lessonId = ReadLong((await ReadData(lesson)).GetProperty("id"));
        var completed = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/pt-lessons/{lessonId}/complete");
        var completedBody = await ReadData(completed);
        completedBody.GetProperty("status").GetString().Should().Be("completed");
        completedBody.GetProperty("confirmedByMemberAt").ValueKind.Should().NotBe(JsonValueKind.Null);
        (await Remain(token, storeId, ptCard)).Should().Be(3);
        var afterComplete = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/pt-packages?memberId={trainee}");
        (await ReadData(afterComplete))[0].GetProperty("remainLessons").GetInt32().Should().Be(3);

        var another = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pt-lessons", new
        {
            ptPackageId = packageId,
            coachId,
            startAt = DateTime.UtcNow.AddDays(1).AddHours(2)
        });
        var cancelled = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/pt-lessons/{ReadLong((await ReadData(another)).GetProperty("id"))}/cancel");
        (await ReadData(cancelled)).GetProperty("status").GetString().Should().Be("cancelled");
        (await Remain(token, storeId, ptCard)).Should().Be(3);

        var detail = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/members/{trainee}");
        var kinds = (await ReadData(detail)).GetProperty("bookings").EnumerateArray().Select(item => item.GetProperty("kind").GetString()).ToArray();
        kinds.Should().Contain("class");
        kinds.Should().Contain("pt");

        var renewed = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{ptCard}/renew", new
        {
            payments = new[] { new { channel = "cash", amount = 400m } }
        }, "pt-renew-1");
        renewed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Remain(token, storeId, ptCard)).Should().Be(7);
        var afterRenew = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/pt-packages?memberId={trainee}");
        var renewedPackage = (await ReadData(afterRenew))[0];
        renewedPackage.GetProperty("remainLessons").GetInt32().Should().Be(7);
        renewedPackage.GetProperty("totalLessons").GetInt32().Should().Be(8);

        var coupons = await Send(token, storeId, HttpMethod.Get, "/api/v1/platform/tickets");
        coupons.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(coupons)).Should().Be(50100);
    }

    private async Task<long> CreateMember(string token, long storeId, string name, string phone)
    {
        var created = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/members", new { name, phone, gender = 1 });
        return ReadLong((await ReadData(created)).GetProperty("id"));
    }

    private async Task<long> CreateCardType(string token, long storeId, string name, string kind, decimal price, int? times, int validDays)
    {
        var created = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/card-types", new
        {
            name,
            kind,
            price,
            times,
            validDays,
            leaveDays = 0,
            sharedAcrossStores = false
        });
        return ReadLong((await ReadData(created)).GetProperty("id"));
    }

    private async Task<long> OpenCard(string token, long storeId, long memberId, long cardTypeId, decimal amount, string idempotencyKey)
    {
        var opened = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", new
        {
            memberId,
            cardTypeId,
            activateMode = "immediate",
            payments = new[] { new { channel = "cash", amount } }
        }, idempotencyKey);
        return ReadLong((await ReadData(opened)).GetProperty("memberCardId"));
    }

    private async Task<int> Remain(string token, long storeId, long cardId)
    {
        var response = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-cards/{cardId}");
        return (await ReadData(response)).GetProperty("card").GetProperty("remainTimes").GetInt32();
    }

    private async Task<JsonElement> Login(string userName, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new { tenantCode = "fitpro", userName, password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await ReadData(response);
    }

    private Task<HttpResponseMessage> Send(string? token, long? storeId, HttpMethod method, string url, object? body = null, string? idempotencyKey = null)
    {
        var request = new HttpRequestMessage(method, url);
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (storeId is not null)
            request.Headers.TryAddWithoutValidation("X-Store-Id", storeId.Value.ToString());
        if (body is not null)
            request.Content = JsonContent.Create(body);
        if (idempotencyKey is not null)
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        return _client.SendAsync(request);
    }

    private static long ReadLong(JsonElement element) =>
        element.ValueKind == JsonValueKind.String ? long.Parse(element.GetString()!) : element.GetInt64();

    private static async Task<int> ReadCode(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        return json.GetProperty("code").GetInt32();
    }

    private static async Task<JsonElement> ReadData(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        json.GetProperty("code").GetInt32().Should().Be(0, json.ToString());
        return json.GetProperty("data");
    }
}
