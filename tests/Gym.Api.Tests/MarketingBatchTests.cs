using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Gym.Api.Tests;

public class MarketingBatchTests : IClassFixture<GymApiFactory>
{
    private readonly HttpClient _client;

    public MarketingBatchTests(GymApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Coupons_campaigns_points_and_messages_cover_the_fifth_batch()
    {
        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        var storeId = ReadLong((await ReadData(me)).GetProperty("stores")[0].GetProperty("id"));

        var viewer = await Login("viewer01", "Passw0rd!");
        var denied = await Send(viewer.GetProperty("accessToken").GetString(), storeId, HttpMethod.Get, "/api/v1/admin/coupons");
        denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadCode(denied)).Should().Be(40303);

        var referrer = await CreateMember(token, storeId, "推荐人", "13700008001");
        var invitee = await CreateMember(token, storeId, "被推荐人", "13700008002");
        var gift = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/coupons", new
        {
            name = "转介绍券",
            type = "cash",
            value = 5m,
            threshold = 0m
        });
        var giftId = ReadLong((await ReadData(gift)).GetProperty("id"));

        var start = DateTime.UtcNow.AddHours(-1);
        var end = DateTime.UtcNow.AddDays(7);
        var referral = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/campaigns", new
        {
            name = "会员转介绍",
            type = "referral",
            startAt = start,
            endAt = end,
            referrerPoints = 100,
            inviteePoints = 20,
            inviteeCouponId = giftId
        });
        var referralBody = await ReadData(referral);
        referralBody.GetProperty("status").GetString().Should().Be("draft");
        referralBody.GetProperty("referrerPoints").GetInt32().Should().Be(100);
        var campaignId = ReadLong(referralBody.GetProperty("id"));
        var online = await Send(token, storeId, HttpMethod.Patch, $"/api/v1/admin/campaigns/{campaignId}/status", new { status = "online" });
        (await ReadData(online)).GetProperty("status").GetString().Should().Be("online");

        var claimed = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/campaigns/{campaignId}/referrals", new
        {
            referrerId = referrer,
            inviteeId = invitee
        });
        var claimedBody = await ReadData(claimed);
        claimedBody.GetProperty("referrerBalance").GetInt32().Should().Be(100);
        claimedBody.GetProperty("inviteeBalance").GetInt32().Should().Be(20);
        var duplicateReferral = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/campaigns/{campaignId}/referrals", new
        {
            referrerId = referrer,
            inviteeId = invitee
        });
        duplicateReferral.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(duplicateReferral)).Should().Be(40900);
        var giftHeld = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-coupons?memberId={invitee}&status=unused");
        (await ReadData(giftHeld)).EnumerateArray().Should().Contain(item => ReadLong(item.GetProperty("couponId")) == giftId);

        var cash = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/coupons", new
        {
            name = "满减券",
            type = "cash",
            value = 10m,
            threshold = 30m
        });
        var cashId = ReadLong((await ReadData(cash)).GetProperty("id"));
        var issued = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/coupons/{cashId}/issue", new { memberIds = new[] { referrer } });
        (await ReadData(issued)).GetProperty("issued").GetInt32().Should().Be(1);
        var again = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/coupons/{cashId}/issue", new { memberIds = new[] { referrer } });
        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(again)).Should().Be(40900);
        var held = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-coupons?memberId={referrer}&status=unused");
        var memberCouponId = ReadLong((await ReadData(held)).EnumerateArray().Single().GetProperty("id"));

        var shortOfThreshold = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            memberId = referrer,
            memberCouponId,
            items = new[] { new { itemType = "retail", qty = 1, price = 20m } },
            payments = new[] { new { channel = "cash", amount = 20m } }
        }, "marketing-pos-threshold");
        shortOfThreshold.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadCode(shortOfThreshold)).Should().Be(40001);

        var redeemed = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            memberId = referrer,
            memberCouponId,
            items = new[] { new { itemType = "retail", qty = 1, price = 40m } },
            payments = new[] { new { channel = "cash", amount = 30m } }
        }, "marketing-pos-coupon");
        var redeemedBody = await ReadData(redeemed);
        redeemedBody.GetProperty("status").GetString().Should().Be("paid");
        redeemedBody.GetProperty("discountAmount").GetDecimal().Should().Be(10m);
        redeemedBody.GetProperty("paidAmount").GetDecimal().Should().Be(30m);
        var used = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-coupons?memberId={referrer}&status=used");
        (await ReadData(used)).EnumerateArray().Single().GetProperty("status").GetString().Should().Be("used");
        var reuse = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            memberId = referrer,
            memberCouponId,
            items = new[] { new { itemType = "retail", qty = 1, price = 40m } },
            payments = new[] { new { channel = "cash", amount = 30m } }
        }, "marketing-pos-reuse");
        reuse.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(reuse)).Should().Be(40900);

        var referrerPoints = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/points/ledgers?memberId={referrer}");
        var referrerRows = (await ReadData(referrerPoints)).EnumerateArray().ToArray();
        referrerRows.Should().Contain(item => item.GetProperty("reason").GetString() == "消费" && item.GetProperty("change").GetInt32() == 30);
        referrerRows.Single(item => item.GetProperty("reason").GetString() == "消费").GetProperty("balance").GetInt32().Should().Be(130);

        var adjusted = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/points/adjust", new
        {
            memberId = referrer,
            change = 5,
            reason = "活动补录"
        });
        (await ReadData(adjusted)).GetProperty("balance").GetInt32().Should().Be(135);
        var overdrawn = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/points/adjust", new
        {
            memberId = referrer,
            change = -1000,
            reason = "扣光"
        });
        overdrawn.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(overdrawn)).Should().Be(40900);

        var discount = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/coupons", new
        {
            name = "八折券",
            type = "discount",
            value = 20m,
            threshold = 0m
        });
        var discountId = ReadLong((await ReadData(discount)).GetProperty("id"));
        await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/coupons/{discountId}/issue", new { memberIds = new[] { invitee } });
        var inviteeCoupons = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-coupons?memberId={invitee}&status=unused");
        var discountCouponId = ReadLong((await ReadData(inviteeCoupons)).EnumerateArray().Single(item => ReadLong(item.GetProperty("couponId")) == discountId).GetProperty("id"));
        var discounted = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            memberId = invitee,
            memberCouponId = discountCouponId,
            items = new[] { new { itemType = "retail", qty = 1, price = 50m } },
            payments = new[] { new { channel = "cash", amount = 40m } }
        }, "marketing-pos-discount");
        var discountedBody = await ReadData(discounted);
        discountedBody.GetProperty("discountAmount").GetDecimal().Should().Be(10m);
        discountedBody.GetProperty("status").GetString().Should().Be("paid");

        var flash = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/campaigns", new
        {
            name = "秒杀水",
            type = "flash",
            startAt = start,
            endAt = end,
            price = 9.9m
        });
        var flashId = ReadLong((await ReadData(flash)).GetProperty("id"));
        var offline = await Send(token, storeId, HttpMethod.Patch, $"/api/v1/admin/campaigns/{flashId}/status", new { status = "offline" });
        (await ReadData(offline)).GetProperty("status").GetString().Should().Be("offline");

        var sms = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/message-templates", new
        {
            name = "到期提醒",
            channel = "sms",
            content = "您的会员即将到期"
        });
        var smsId = ReadLong((await ReadData(sms)).GetProperty("id"));
        var broadcast = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/messages/broadcast", new
        {
            templateId = smsId,
            memberIds = new[] { referrer }
        });
        (await ReadData(broadcast)).GetProperty("sent").GetInt32().Should().Be(1);
        var wechat = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/message-templates", new
        {
            name = "上课提醒",
            channel = "wechat",
            content = "明天有课"
        });
        var wechatId = ReadLong((await ReadData(wechat)).GetProperty("id"));
        await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/messages/broadcast", new
        {
            templateId = wechatId,
            memberIds = new[] { invitee }
        });
        var sends = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/message-sends");
        var sendRows = (await ReadData(sends)).EnumerateArray().ToArray();
        sendRows.Should().Contain(item => item.GetProperty("channel").GetString() == "sms" && item.GetProperty("status").GetString() == "sent" && item.GetProperty("providerRef").GetString()!.StartsWith("stub-sms-") && item.GetProperty("target").GetString() == "137****8001");
        sendRows.Should().Contain(item => item.GetProperty("channel").GetString() == "wechat" && item.GetProperty("providerRef").GetString()!.StartsWith("stub-wechat-"));

        var employees = await Send(token, storeId, HttpMethod.Get, "/api/v1/platform/tickets");
        employees.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(employees)).Should().Be(50100);
        var memberCoupons = await Send(token, storeId, HttpMethod.Get, "/api/v1/platform/announcements");
        memberCoupons.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(memberCoupons)).Should().Be(50100);
    }

    private async Task<long> CreateMember(string token, long storeId, string name, string phone)
    {
        var created = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/members", new { name, phone, gender = 1 });
        return ReadLong((await ReadData(created)).GetProperty("id"));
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
