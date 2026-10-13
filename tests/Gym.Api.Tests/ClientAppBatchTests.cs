using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace Gym.Api.Tests;

public class ClientAppBatchTests : IClassFixture<GymApiFactory>
{
    private static readonly Regex OffsetTime = new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:\d{2})$", RegexOptions.Compiled);
    private readonly HttpClient _client;

    public ClientAppBatchTests(GymApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Member_and_coach_apps_audit_and_upload_cover_the_seventh_batch()
    {
        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        var storeId = ReadLong((await ReadData(me)).GetProperty("stores")[0].GetProperty("id"));

        var viewer = await Login("viewer01", "Passw0rd!");
        var viewerToken = viewer.GetProperty("accessToken").GetString()!;
        var deniedAudit = await Send(viewerToken, storeId, HttpMethod.Get, "/api/v1/admin/audit-logs");
        deniedAudit.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var deniedUpload = await Send(viewerToken, storeId, HttpMethod.Post, "/api/v1/admin/files/upload-token", new { fileName = "a.png", contentType = "image/png" });
        deniedUpload.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var memberId = await CreateMember(token, storeId, "小程序会员", "13600009001");
        var logs = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/audit-logs?entity=Member"));
        logs.GetProperty("total").GetInt32().Should().BeGreaterThan(0);
        logs.GetProperty("items").EnumerateArray().Should().Contain(item =>
            item.GetProperty("entity").GetString() == "Member"
            && item.GetProperty("action").GetString() == "Created"
            && OffsetTime.IsMatch(item.GetProperty("at").GetString()!));

        var upload = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/files/upload-token", new { fileName = "头像.png", contentType = "image/png" }));
        upload.GetProperty("uploadUrl").GetString().Should().StartWith("stub-upload://");
        upload.GetProperty("fileUrl").GetString().Should().Contain("头像.png");
        OffsetTime.IsMatch(upload.GetProperty("expireAt").GetString()!).Should().BeTrue();
        var badFile = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/files/upload-token", new { fileName = "../secret.png" });
        badFile.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var phoneLogin = await _client.PostAsJsonAsync("/api/v1/member/auth/phone-login", new { tenantCode = "fitpro", phone = "13600009001", code = "000000" });
        var memberAuth = await ReadData(phoneLogin);
        var memberToken = memberAuth.GetProperty("accessToken").GetString()!;
        memberAuth.GetProperty("needBindPhone").GetBoolean().Should().BeFalse();
        ReadLong(memberAuth.GetProperty("memberId")).Should().Be(memberId);
        var badCode = await _client.PostAsJsonAsync("/api/v1/member/auth/phone-login", new { tenantCode = "fitpro", phone = "13600009001", code = "123456" });
        badCode.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var wx = await ReadData(await _client.PostAsJsonAsync("/api/v1/member/auth/wx-login", new { tenantCode = "fitpro", code = "wx-demo-code" }));
        wx.GetProperty("needBindPhone").GetBoolean().Should().BeTrue();
        var wxId = ReadLong(wx.GetProperty("memberId"));
        var wxAgain = await ReadData(await _client.PostAsJsonAsync("/api/v1/member/auth/wx-login", new { tenantCode = "fitpro", code = "wx-demo-code" }));
        ReadLong(wxAgain.GetProperty("memberId")).Should().Be(wxId);
        var wxToken = wx.GetProperty("accessToken").GetString()!;
        var bound = await ReadData(await Send(wxToken, storeId, HttpMethod.Post, "/api/v1/member/auth/bind-phone", new { phone = "13600009002" }));
        bound.GetProperty("phone").GetString().Should().Be("13600009002");
        bound.GetProperty("needBindPhone").GetBoolean().Should().BeFalse();
        var duplicatePhone = await Send(wxToken, storeId, HttpMethod.Post, "/api/v1/member/auth/bind-phone", new { phone = "13600009001" });
        duplicatePhone.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var staffOnMember = await Send(token, storeId, HttpMethod.Get, "/api/v1/member/cards");
        staffOnMember.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var memberOnCoach = await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/coach/today");
        memberOnCoach.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var frontOnCoach = await Send(token, storeId, HttpMethod.Get, "/api/v1/coach/today");
        frontOnCoach.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var profile = await ReadData(await Send(memberToken, storeId, HttpMethod.Put, "/api/v1/member/profile", new { name = "小程序会员", gender = 2, avatarUrl = "stub-file://avatar" }));
        profile.GetProperty("phone").GetString().Should().Be("13600009001");
        profile.GetProperty("gender").GetInt32().Should().Be(2);
        var home = await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/home"));
        home.GetProperty("storeName").GetString().Should().Be("旗舰店");
        (await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/stores"))).EnumerateArray().Should().Contain(item => item.GetProperty("name").GetString() == "旗舰店");

        var timesType = await CreateCardType(token, storeId, "会员次卡", "times", 100m, 8, 60);
        var ptType = await CreateCardType(token, storeId, "会员私教", "pt", 400m, 4, 90);
        await OpenCard(token, storeId, memberId, timesType, 100m, "client-open-times");
        await OpenCard(token, storeId, memberId, ptType, 400m, "client-open-pt");
        var cards = await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/cards"));
        cards.EnumerateArray().Should().Contain(item => item.GetProperty("kind").GetString() == "times" && item.GetProperty("remainTimes").GetInt32() == 8);
        (await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/card-types"))).EnumerateArray().Should().Contain(item => item.GetProperty("name").GetString() == "会员次卡");

        var entry = await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/entry-code"));
        var entryCode = entry.GetProperty("code").GetString()!;
        entryCode.Should().StartWith("EC");
        entry.GetProperty("expiresIn").GetInt32().Should().Be(30);
        OffsetTime.IsMatch(entry.GetProperty("expireAt").GetString()!).Should().BeTrue();
        var checkedIn = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/checkins", new { method = "qrcode", credential = entryCode }));
        checkedIn.GetProperty("memberName").GetString().Should().Be("小程序会员");
        var reused = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/checkins", new { method = "qrcode", credential = entryCode });
        reused.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/checkins"))).GetProperty("total").GetInt32().Should().BeGreaterThan(0);

        var coaches = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/class-schedules/coaches");
        var coachId = ReadLong((await ReadData(coaches)).EnumerateArray().Single(item => item.GetProperty("position").GetString() == "教练").GetProperty("id"));
        var template = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/course-templates", new { name = "会员团课", duration = 45, capacity = 10 }));
        var templateId = ReadLong(template.GetProperty("id"));
        var soon = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-schedules", new
        {
            courseTemplateId = templateId,
            coachId,
            startAt = DateTime.UtcNow.AddHours(8),
            capacity = 8
        }));
        var later = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-schedules", new
        {
            courseTemplateId = templateId,
            coachId,
            startAt = DateTime.UtcNow.AddDays(2),
            capacity = 8
        }));
        var laterId = ReadLong(later.GetProperty("id"));
        var booked = await ReadData(await Send(memberToken, storeId, HttpMethod.Post, "/api/v1/member/class-bookings", new { scheduleId = laterId }));
        booked.GetProperty("status").GetString().Should().Be("booked");
        var bookingId = ReadLong(booked.GetProperty("id"));
        (await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/bookings"))).EnumerateArray().Should().Contain(item => item.GetProperty("courseName").GetString() == "会员团课");
        var cancelled = await ReadData(await Send(memberToken, storeId, HttpMethod.Post, $"/api/v1/member/class-bookings/{bookingId}/cancel"));
        cancelled.GetProperty("status").GetString().Should().Be("cancelled");

        var coachLogin = await Login("coach01", "Passw0rd!");
        var coachToken = coachLogin.GetProperty("accessToken").GetString()!;
        var coachMe = await ReadData(await Send(coachToken, storeId, HttpMethod.Get, "/api/v1/auth/me"));
        coachMe.GetProperty("roles").EnumerateArray().Select(item => item.GetString()).Should().Equal("coach");
        coachMe.GetProperty("permissions").EnumerateArray().Select(item => item.GetString()).Should().BeEquivalentTo(
            "member:view", "class:view", "class:book", "pt:view", "pt:book", "pt:complete", "sales:view", "sales:edit", "commission:view");
        var coachDenied = await Send(coachToken, storeId, HttpMethod.Get, "/api/v1/admin/card-types");
        coachDenied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadCode(coachDenied)).Should().Be(40303);
        var savedSlots = await ReadData(await Send(coachToken, storeId, HttpMethod.Put, "/api/v1/coach/schedule", new
        {
            slots = Enumerable.Range(1, 7).Select(day => new { weekday = day, startTime = "08:00", endTime = "21:00" }).ToArray()
        }));
        savedSlots.GetArrayLength().Should().Be(7);
        var today = await ReadData(await Send(coachToken, storeId, HttpMethod.Get, "/api/v1/coach/today"));
        today.GetProperty("classes").EnumerateArray().Should().Contain(item => ReadLong(item.GetProperty("id")) == ReadLong(soon.GetProperty("id")));

        var slots = await ReadData(await Send(memberToken, storeId, HttpMethod.Get, $"/api/v1/member/coaches/{coachId}/slots"));
        slots.GetArrayLength().Should().BeGreaterThan(0);
        var startAt = slots[0].GetProperty("startAt").GetString();
        OffsetTime.IsMatch(startAt!).Should().BeTrue();
        var lesson = await ReadData(await Send(memberToken, storeId, HttpMethod.Post, "/api/v1/member/pt-lessons", new { coachId, startAt, note = "体验" }));
        lesson.GetProperty("status").GetString().Should().Be("booked");
        var lessonId = ReadLong(lesson.GetProperty("id"));
        var started = await ReadData(await Send(coachToken, storeId, HttpMethod.Post, $"/api/v1/coach/pt-lessons/{lessonId}/start"));
        var confirmCode = started.GetProperty("confirmCode").GetString()!;
        confirmCode.Should().MatchRegex(@"^\d{6}$");
        var wrong = await Send(memberToken, storeId, HttpMethod.Post, $"/api/v1/member/pt-lessons/{lessonId}/confirm", new { code = confirmCode == "000000" ? "000001" : "000000" });
        wrong.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var confirmed = await ReadData(await Send(memberToken, storeId, HttpMethod.Post, $"/api/v1/member/pt-lessons/{lessonId}/confirm", new { code = confirmCode }));
        confirmed.GetProperty("status").GetString().Should().Be("completed");
        confirmed.GetProperty("confirmedByMemberAt").GetString().Should().MatchRegex(OffsetTime.ToString());

        var students = await ReadData(await Send(coachToken, storeId, HttpMethod.Get, "/api/v1/coach/students"));
        students.EnumerateArray().Should().Contain(item => ReadLong(item.GetProperty("id")) == memberId);
        var recorded = await ReadData(await Send(coachToken, storeId, HttpMethod.Post, $"/api/v1/coach/students/{memberId}/training-records", new { ptLessonId = lessonId, content = "深蹲三组" }));
        recorded.GetProperty("content").GetString().Should().Be("深蹲三组");
        var detail = await ReadData(await Send(coachToken, storeId, HttpMethod.Get, $"/api/v1/coach/students/{memberId}"));
        detail.GetProperty("records").EnumerateArray().Should().Contain(item => item.GetProperty("content").GetString() == "深蹲三组");
        detail.GetProperty("phone").GetString().Should().Contain("****");
        var performance = await ReadData(await Send(coachToken, storeId, HttpMethod.Get, "/api/v1/coach/performance"));
        performance.GetProperty("month").GetString().Should().MatchRegex(@"^\d{4}-\d{2}$");
        performance.GetProperty("completedLessons").GetInt32().Should().BeGreaterThan(0);
        performance.GetProperty("classSessions").GetInt32().Should().BeGreaterThan(0);

        var lead = await ReadData(await Send(coachToken, storeId, HttpMethod.Post, "/api/v1/coach/leads", new { name = "体验线索", phone = "13600009003", source = "到店" }));
        var leadId = ReadLong(lead.GetProperty("id"));
        lead.GetProperty("stage").GetString().Should().Be("following");
        await Send(coachToken, storeId, HttpMethod.Post, $"/api/v1/coach/leads/{leadId}/follow-ups", new { content = "约了体验课", method = "phone" });
        (await ReadData(await Send(coachToken, storeId, HttpMethod.Get, "/api/v1/coach/leads"))).EnumerateArray().Should().Contain(item => ReadLong(item.GetProperty("id")) == leadId);

        var coupon = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/coupons", new { name = "会员券", type = "cash", value = 15m, threshold = 0m }));
        await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/coupons/{ReadLong(coupon.GetProperty("id"))}/issue", new { memberIds = new[] { memberId } });
        (await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/coupons"))).EnumerateArray().Should().Contain(item => item.GetProperty("name").GetString() == "会员券" && item.GetProperty("status").GetString() == "unused");
        await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/points/adjust", new { memberId, change = 30, reason = "到店" });
        (await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/points"))).GetProperty("balance").GetInt32().Should().Be(30);

        var order = await ReadData(await Send(memberToken, storeId, HttpMethod.Post, "/api/v1/member/orders", new { cardTypeId = timesType }, "member-order-1"));
        order.GetProperty("status").GetString().Should().Be("pending");
        order.GetProperty("totalAmount").GetDecimal().Should().Be(100m);
        OffsetTime.IsMatch(order.GetProperty("createdAt").GetString()!).Should().BeTrue();
        var orderId = ReadLong(order.GetProperty("id"));
        var pay = await ReadData(await Send(memberToken, storeId, HttpMethod.Post, $"/api/v1/member/orders/{orderId}/wx-pay", null, "member-pay-1"));
        pay.GetProperty("package").GetString().Should().Be($"prepay_id=stub-{orderId}");
        pay.GetProperty("appId").GetString().Should().Be("wx-stub");
        (await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/orders"))).EnumerateArray().Should().Contain(item => ReadLong(item.GetProperty("id")) == orderId && item.GetProperty("status").GetString() == "pending");

        var contractTemplate = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/contract-templates", new { name = "小程序协议", content = "同意规则" }));
        var contract = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/contracts", new { memberId, templateId = ReadLong(contractTemplate.GetProperty("id")) }));
        var contractId = ReadLong(contract.GetProperty("id"));
        var signed = await ReadData(await Send(memberToken, storeId, HttpMethod.Post, $"/api/v1/member/contracts/{contractId}/sign"));
        signed.GetProperty("status").GetString().Should().Be("signed");
        signed.GetProperty("fileUrl").GetString().Should().StartWith("stub-esign://");
        var signedAgain = await Send(memberToken, storeId, HttpMethod.Post, $"/api/v1/member/contracts/{contractId}/sign");
        signedAgain.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/contracts"))).EnumerateArray().Should().Contain(item => item.GetProperty("status").GetString() == "signed");
        (await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/body-tests"))).GetArrayLength().Should().Be(0);

        var platform = await Send(token, storeId, HttpMethod.Get, "/api/v1/platform/tickets");
        platform.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(platform)).Should().Be(50100);
        var sms = await _client.PostAsJsonAsync("/api/v1/auth/sms-login", new { });
        sms.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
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

    private async Task OpenCard(string token, long storeId, long memberId, long cardTypeId, decimal amount, string idempotencyKey)
    {
        var opened = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", new
        {
            memberId,
            cardTypeId,
            activateMode = "immediate",
            payments = new[] { new { channel = "cash", amount } }
        }, idempotencyKey);
        opened.StatusCode.Should().Be(HttpStatusCode.OK);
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
