using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Gym.Application.Abstractions;
using Gym.Application.Auth;
using Gym.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.Tests;

public class GapFeaturesTests : IClassFixture<GymApiFactory>
{
    private readonly GymApiFactory _factory;
    private readonly HttpClient _client;

    public GapFeaturesTests(GymApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Platform_sms_invoice_coupon_files_and_ops_gaps_work_without_merchant_accounts()
    {
        var login = await Login("fitpro", "frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await ReadData(await Send(token, null, HttpMethod.Get, "/api/v1/auth/me"));
        var storeId = ReadLong(me.GetProperty("stores")[0].GetProperty("id"));
        var tenantId = ReadLong(me.GetProperty("tenantId"));

        var codeSent = await ReadData(await _client.PostAsJsonAsync("/api/v1/auth/sms-code", new { tenantCode = "fitpro", phone = "13800001111" }));
        codeSent.GetProperty("sent").GetBoolean().Should().BeTrue();
        var debugCode = codeSent.GetProperty("debugCode").GetString();
        debugCode.Should().MatchRegex("^[0-9]{6}$");
        var tooSoon = await _client.PostAsJsonAsync("/api/v1/auth/sms-code", new { tenantCode = "fitpro", phone = "13800001111" });
        tooSoon.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        var smsLogin = await ReadData(await _client.PostAsJsonAsync("/api/v1/auth/sms-login", new { tenantCode = "fitpro", phone = "13800001111", code = debugCode }));
        smsLogin.GetProperty("accessToken").GetString().Should().NotBeNullOrWhiteSpace();
        var reused = await _client.PostAsJsonAsync("/api/v1/auth/sms-login", new { tenantCode = "fitpro", phone = "13800001111", code = debugCode });
        reused.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var cache = _factory.Services.GetRequiredService<ICacheService>();
        await cache.SetAsync(StaffSmsKeys.Hour(tenantId, "13800001111"), 5, TimeSpan.FromHours(1));
        var capped = await _client.PostAsJsonAsync("/api/v1/auth/sms-code", new { tenantCode = "fitpro", phone = "13800001111" });
        capped.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);

        var memberId = await CreateMember(token, storeId, "用券会员", "13600007001");
        var cardTypeId = await CreateCardType(token, storeId, "券后次卡", 100m);
        var coupon = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/coupons", new { name = "开卡券", type = "cash", value = 20m, threshold = 0m }));
        await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/coupons/{ReadLong(coupon.GetProperty("id"))}/issue", new { memberIds = new[] { memberId } });
        var heldId = ReadLong((await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-coupons?memberId={memberId}"))).EnumerateArray().Single().GetProperty("id"));
        var wrongPay = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", new
        {
            memberId,
            cardTypeId,
            activateMode = "immediate",
            couponId = heldId,
            payments = new[] { new { channel = "cash", amount = 100m } }
        }, "coupon-wrong");
        wrongPay.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var opened = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", new
        {
            memberId,
            cardTypeId,
            activateMode = "immediate",
            couponId = heldId,
            payments = new[] { new { channel = "cash", amount = 80m } }
        }, "coupon-open"));
        opened.GetProperty("payStatus").GetString().Should().Be("paid");
        var memberCardId = ReadLong(opened.GetProperty("memberCardId"));
        (await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-coupons?memberId={memberId}&status=used"))).EnumerateArray().Should().ContainSingle();

        var upload = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/files/upload-token", new { fileName = "photo.png", contentType = "image/png" }));
        var uploadRequest = new HttpRequestMessage(HttpMethod.Post, upload.GetProperty("uploadUrl").GetString());
        uploadRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        uploadRequest.Headers.TryAddWithoutValidation("X-Store-Id", storeId.ToString());
        uploadRequest.Content = new ByteArrayContent(new byte[] { 9, 8, 7, 6 });
        uploadRequest.Content.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var uploaded = await ReadData(await _client.SendAsync(uploadRequest));
        ReadLong(uploaded.GetProperty("size")).Should().Be(4);
        var download = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/files/" + uploaded.GetProperty("token").GetString());
        download.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        download.Headers.TryAddWithoutValidation("X-Store-Id", storeId.ToString());
        var file = await _client.SendAsync(download);
        file.StatusCode.Should().Be(HttpStatusCode.OK);
        (await file.Content.ReadAsByteArrayAsync()).Should().Equal(9, 8, 7, 6);
        var anonymous = await _client.GetAsync("/api/v1/admin/files/" + uploaded.GetProperty("token").GetString());
        anonymous.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var invoice = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/invoices", new { title = "用券会员", amount = 80m, kind = "personal", memberId }));
        invoice.GetProperty("status").GetString().Should().Be("pending");
        var invoiceId = ReadLong(invoice.GetProperty("id"));
        var issued = await ReadData(await Send(token, storeId, HttpMethod.Patch, $"/api/v1/admin/invoices/{invoiceId}/status", new { status = "issued", invoiceNo = "INV-1" }));
        issued.GetProperty("status").GetString().Should().Be("issued");
        issued.GetProperty("invoiceNo").GetString().Should().Be("INV-1");
        (await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/invoices?status=issued"))).GetProperty("items").EnumerateArray().Should().Contain(item => item.GetProperty("invoiceNo").GetString() == "INV-1");

        var approval = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/card-approvals", new { memberCardId, opType = "refund", amount = 80m, reason = "试用退卡" }));
        approval.GetProperty("status").GetString().Should().Be("pending");
        var approved = await ReadData(await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/card-approvals/{ReadLong(approval.GetProperty("id"))}/approve", new { reason = "同意" }));
        approved.GetProperty("status").GetString().Should().Be("approved");
        var ops = (await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-cards/{memberCardId}"))).GetProperty("operations");
        ops.EnumerateArray().Should().Contain(item => item.GetProperty("opType").GetString() == "approval");

        var shift = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/shifts", new { shiftName = "morning", cashOpen = 200m, note = "早班" }));
        var closed = await ReadData(await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/shifts/{ReadLong(shift.GetProperty("id"))}/close", new { cashClose = 260m, note = "现金相符" }));
        closed.GetProperty("status").GetString().Should().Be("closed");
        closed.GetProperty("cashSales").GetDecimal().Should().Be(0m);

        var employeeId = ReadLong((await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/employees"))).EnumerateArray().First(item => item.GetProperty("userName").GetString() == "frontdesk01").GetProperty("id"));
        var chinaDay = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai")).ToString("yyyy-MM-dd");
        await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/staff-shifts", new { employeeId, workDate = chinaDay, startTime = "23:59", endTime = "23:59" });
        var clock = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/attendance/clock-in", new { employeeId }));
        clock.GetProperty("status").GetString().Should().BeOneOf("present", "late");
        var clockOut = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/attendance/clock-out", new { employeeId }));
        clockOut.GetProperty("checkOutAt").ValueKind.Should().NotBe(JsonValueKind.Null);

        var device = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/devices", new { type = "gate", brand = "模拟闸机" }));
        var repair = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/maintenance", new { deviceId = ReadLong(device.GetProperty("id")), kind = "repair", title = "闸机卡顿", content = "早上复位失败" }));
        var done = await ReadData(await Send(token, storeId, HttpMethod.Patch, $"/api/v1/admin/maintenance/{ReadLong(repair.GetProperty("id"))}/status", new { status = "done" }));
        done.GetProperty("status").GetString().Should().Be("done");
        done.GetProperty("finishedAt").ValueKind.Should().NotBe(JsonValueKind.Null);

        var checkin = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/checkins", new { method = "manual", credential = "13600007001" }));
        (await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/checkins/stats/live"))).GetProperty("inGym").GetInt32().Should().BeGreaterThan(0);
        var checkinId = ReadLong(checkin.GetProperty("checkinId"));
        await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/checkins/{checkinId}/checkout");
        (await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/checkins/exits"))).GetProperty("items").EnumerateArray().Should().Contain(item => ReadLong(item.GetProperty("id")) == checkinId);

        var photo = await ReadData(await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/members/{memberId}/body-tests", new { height = 170m, weight = 60m, photos = new[] { "https://example.test/before.jpg" } }));
        photo.GetProperty("photos").EnumerateArray().Should().ContainSingle(item => item.GetString() == "https://example.test/before.jpg");

        var template = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/course-templates", new { name = "评价课", duration = 30, capacity = 5 }));
        var schedule = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-schedules", new { courseTemplateId = ReadLong(template.GetProperty("id")), startAt = DateTime.UtcNow.AddDays(1), capacity = 5 }));
        var scheduleId = ReadLong(schedule.GetProperty("id"));
        var review = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-reviews", new { scheduleId, memberId, score = 5, comment = "很累但很好" }));
        review.GetProperty("score").GetInt32().Should().Be(5);
        var duplicateReview = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/class-reviews", new { scheduleId, memberId, score = 4 });
        duplicateReview.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var sleepyId = await CreateMember(token, storeId, "沉睡会员", "13600007002");
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
            var sleepy = await db.Members.IgnoreQueryFilters().FirstAsync(item => item.Id == sleepyId);
            sleepy.CreatedAt = DateTime.UtcNow.AddDays(-45);
            await db.SaveChangesAsync();
        }

        var dormant = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/members/dormant?days=30"));
        dormant.EnumerateArray().Should().Contain(item => ReadLong(item.GetProperty("id")) == sleepyId);
        var recalled = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/members/recall", new { memberIds = new[] { sleepyId }, content = "回来锻炼" }));
        recalled.GetProperty("sent").GetInt32().Should().Be(1);

        await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/tickets", new { title = "打印机缺纸", content = "前台小票机没纸了", contact = "前台" });

        var platformLogin = await Login("platform", "platform01", "Passw0rd!");
        var platformToken = platformLogin.GetProperty("accessToken").GetString()!;
        var plans = await ReadData(await Send(platformToken, null, HttpMethod.Get, "/api/v1/platform/plans"));
        plans.EnumerateArray().Should().Contain(item => item.GetProperty("code").GetString() == "pro");
        var createdTenant = await ReadData(await Send(platformToken, null, HttpMethod.Post, "/api/v1/platform/tenants", new
        {
            code = "demo9",
            name = "演示店",
            plan = "basic",
            maxStores = 2,
            adminUserName = "boss01",
            adminPassword = "Passw0rd!"
        }));
        var demoId = ReadLong(createdTenant.GetProperty("id"));
        await Send(platformToken, null, HttpMethod.Put, $"/api/v1/platform/tenants/{demoId}", new { name = "演示店已改", plan = "pro", maxStores = 3, contactPhone = "010-12345678" });
        var boss = await Login("demo9", "boss01", "Passw0rd!");
        (await ReadData(await Send(boss.GetProperty("accessToken").GetString()!, null, HttpMethod.Get, "/api/v1/auth/me"))).GetProperty("roles").EnumerateArray().Should().Contain(item => item.GetString() == "boss");
        await Send(platformToken, null, HttpMethod.Patch, $"/api/v1/platform/tenants/{demoId}/status", new { status = "disabled" });
        var disabled = await _client.PostAsJsonAsync("/api/v1/auth/login", new { tenantCode = "demo9", userName = "boss01", password = "Passw0rd!" });
        disabled.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var notice = await ReadData(await Send(platformToken, null, HttpMethod.Post, "/api/v1/platform/announcements", new { title = "停机维护", content = "今晚 23 点升级" }));
        notice.GetProperty("title").GetString().Should().Be("停机维护");
        (await ReadData(await Send(platformToken, null, HttpMethod.Get, "/api/v1/platform/tickets"))).EnumerateArray().Should().Contain(item => item.GetProperty("title").GetString() == "打印机缺纸");
        var platformFile = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/files/" + uploaded.GetProperty("token").GetString());
        platformFile.Headers.Authorization = new AuthenticationHeaderValue("Bearer", platformToken);
        (await _client.SendAsync(platformFile)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var memberLogin = await ReadData(await _client.PostAsJsonAsync("/api/v1/member/auth/phone-login", new { tenantCode = "fitpro", phone = "13600007001", code = "000000" }));
        var memberToken = memberLogin.GetProperty("accessToken").GetString()!;
        var order = await ReadData(await Send(memberToken, storeId, HttpMethod.Post, "/api/v1/member/orders", new { cardTypeId }, "gap-order"));
        var orderNo = order.GetProperty("orderNo").GetString()!;
        var body = "{\"eventId\":\"evt-gap-1\",\"orderNo\":\"" + orderNo + "\",\"tradeNo\":\"T-gap\",\"amount\":100.00,\"status\":\"paid\"}";
        var paid = await ReadData(await Notify("/api/v1/pay/notify/wechat", body, Sign("test-notify-secret", body)));
        paid.GetProperty("applied").GetBoolean().Should().BeTrue();
        paid.GetProperty("duplicate").GetBoolean().Should().BeFalse();
        var again = await ReadData(await Notify("/api/v1/pay/notify/wechat", body, Sign("test-notify-secret", body)));
        again.GetProperty("duplicate").GetBoolean().Should().BeTrue();
        var badSign = await Notify("/api/v1/pay/notify/wechat", body, "deadbeef");
        badSign.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var alipay = await Notify("/api/v1/pay/notify/alipay", body, Sign("test-notify-secret", body));
        alipay.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(alipay)).Should().Be(50100);

        var templateContract = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/contract-templates", new { name = "入会协议", content = "同意规则" }));
        var contract = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/contracts", new { memberId, templateId = ReadLong(templateContract.GetProperty("id")) }));
        var contractId = ReadLong(contract.GetProperty("id"));
        var esignBody = "{\"eventId\":\"es-gap-1\",\"contractId\":\"" + contractId + "\",\"status\":\"signed\"}";
        var signed = await ReadData(await Notify("/api/v1/esign/notify", esignBody, Sign("test-esign-secret", esignBody)));
        signed.GetProperty("applied").GetBoolean().Should().BeTrue();
        (await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/contracts/{contractId}"))).GetProperty("status").GetString().Should().Be("signed");
        var signedAgain = await ReadData(await Notify("/api/v1/esign/notify", esignBody, Sign("test-esign-secret", esignBody)));
        signedAgain.GetProperty("duplicate").GetBoolean().Should().BeTrue();
    }

    private static string Sign(string secret, string body)
    {
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
    }

    private Task<HttpResponseMessage> Notify(string url, string body, string signature)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("X-Gym-Signature", signature);
        return _client.SendAsync(request);
    }

    private async Task<long> CreateMember(string token, long storeId, string name, string phone)
    {
        var created = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/members", new { name, phone, gender = 1 });
        return ReadLong((await ReadData(created)).GetProperty("id"));
    }

    private async Task<long> CreateCardType(string token, long storeId, string name, decimal price)
    {
        var created = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/card-types", new
        {
            name,
            kind = "times",
            price,
            times = 10,
            validDays = 30,
            leaveDays = 0,
            sharedAcrossStores = false
        });
        return ReadLong((await ReadData(created)).GetProperty("id"));
    }

    private async Task<JsonElement> Login(string tenantCode, string userName, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new { tenantCode, userName, password });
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
