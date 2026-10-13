using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FluentAssertions;
using Gym.Api.Http;

namespace Gym.Api.Tests;

public class MemberCardBatchTests : IClassFixture<GymApiFactory>
{
    private readonly HttpClient _client;

    public MemberCardBatchTests(GymApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Members_and_card_operations_cover_the_first_batch()
    {
        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        var meText = await me.Content.ReadAsStringAsync();
        meText.Should().Contain("\"id\":\"");
        using var meJson = JsonDocument.Parse(meText);
        var storeId = ReadLong(meJson.RootElement.GetProperty("data").GetProperty("stores")[0].GetProperty("id"));

        var tag = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/member-tags", new { name = "夜训" });
        var tagId = ReadLong((await ReadData(tag)).GetProperty("id"));

        var created = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/members", new
        {
            name = "周会员",
            phone = "13600001001",
            gender = 1,
            birthday = "1994-03-03",
            source = "walk_in",
            tagIds = new[] { tagId.ToString() },
            remark = "前台备注"
        });
        var member = await ReadData(created);
        member.GetProperty("id").ValueKind.Should().Be(JsonValueKind.String);
        var memberId = ReadLong(member.GetProperty("id"));
        member.GetProperty("phone").GetString().Should().Be("136****1001");

        var listed = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/members?keyword=周会员&tagId={tagId}&birthdayMonth=3");
        (await ReadData(listed)).GetProperty("total").GetInt32().Should().Be(1);

        var detail = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/members/{memberId}");
        (await ReadData(detail)).GetProperty("tags")[0].GetProperty("name").GetString().Should().Be("夜训");

        var bodyTest = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/members/{memberId}/body-tests", new
        {
            height = 175.5m,
            weight = 70m,
            bodyFat = 18.2m,
            muscleMass = 32m,
            data = "{\"chest\":95}"
        });
        bodyTest.StatusCode.Should().Be(HttpStatusCode.OK);
        var tests = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/members/{memberId}/body-tests");
        (await ReadData(tests)).GetArrayLength().Should().Be(1);

        var other = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/members", new { name = "受让人", phone = "13600001002", gender = 2 });
        var otherId = ReadLong((await ReadData(other)).GetProperty("id"));

        var periodType = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/card-types", new
        {
            name = "月卡",
            kind = "period",
            price = 300m,
            validDays = 30,
            leaveDays = 10,
            sharedAcrossStores = false
        });
        var periodTypeId = ReadLong((await ReadData(periodType)).GetProperty("id"));

        var openJson = $$"""
        {"memberId":"{{memberId}}","cardTypeId":"{{periodTypeId}}","activateMode":"immediate","couponId":null,"payments":[{"channel":"cash","amount":300}]}
        """;
        var opened = await SendRaw(token, storeId, "/api/v1/admin/member-cards", openJson, "open-period");
        opened.StatusCode.Should().Be(HttpStatusCode.OK);
        var cardId = ReadLong((await ReadData(opened)).GetProperty("memberCardId"));

        var left = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{cardId}/leave", new { days = 3 }, "leave-1");
        (await ReadData(left)).GetProperty("status").GetString().Should().Be("frozen");

        var resumed = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{cardId}/resume", idempotencyKey: "resume-1");
        (await ReadData(resumed)).GetProperty("status").GetString().Should().Be("active");

        var extended = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{cardId}/extend", new { days = 2, reason = "补偿" }, "extend-1");
        extended.StatusCode.Should().Be(HttpStatusCode.OK);

        var timesType = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/card-types", new
        {
            name = "二十次卡",
            kind = "times",
            price = 200m,
            times = 20,
            validDays = 60,
            leaveDays = 0,
            sharedAcrossStores = false
        });
        var timesTypeId = ReadLong((await ReadData(timesType)).GetProperty("id"));
        var upgraded = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{cardId}/upgrade", new
        {
            cardTypeId = timesTypeId,
            payments = new[] { new { channel = "wechat", amount = 0m } }
        }, "upgrade-bad");
        upgraded.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var due = 200m - 300m;
        if (due < 0) due = 0;
        var upgrade = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{cardId}/upgrade", new
        {
            cardTypeId = timesTypeId,
            payments = due == 0 ? Array.Empty<object>() : new object[] { new { channel = "cash", amount = due } }
        }, "upgrade-1");
        upgrade.StatusCode.Should().Be(HttpStatusCode.OK);

        var renewed = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{cardId}/renew", new
        {
            payments = new[] { new { channel = "cash", amount = 200m } }
        }, "renew-1");
        (await ReadData(renewed)).GetProperty("payStatus").GetString().Should().Be("paid");
        var afterRenew = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-cards/{cardId}");
        var renewDetail = await ReadData(afterRenew);
        renewDetail.GetProperty("card").GetProperty("remainTimes").GetInt32().Should().Be(40);
        renewDetail.GetProperty("operations").GetArrayLength().Should().BeGreaterThan(2);

        var transferred = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{cardId}/transfer", new { targetMemberId = otherId }, "transfer-1");
        ReadLong((await ReadData(transferred)).GetProperty("memberId")).Should().Be(otherId);

        var preview = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{cardId}/refund/preview", idempotencyKey: "preview-1");
        (await ReadData(preview)).GetProperty("amount").GetDecimal().Should().BeGreaterThan(0);
        var refunded = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{cardId}/refund", new { reason = "会员搬家" }, "refund-1");
        (await ReadData(refunded)).GetProperty("status").GetString().Should().Be("refunded");

        var merged = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/members/{memberId}/merge", new { sourceId = otherId });
        merged.StatusCode.Should().Be(HttpStatusCode.OK);
        var missingSource = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/members/{otherId}");
        missingSource.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var sheet = TabularFile.WriteXlsx(["姓名", "手机号", "性别", "来源"], [["导入会员", "13600001003", "女", "导入"]]);
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent(sheet), "file", "members.xlsx");
        var import = await SendContent(token, storeId, "/api/v1/admin/members/import", content);
        (await ReadData(import)).GetProperty("created").GetInt32().Should().Be(1);

        var export = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/members/export?keyword=周会员");
        export.StatusCode.Should().Be(HttpStatusCode.OK);
        export.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        (await export.Content.ReadAsByteArrayAsync())[0].Should().Be((byte)'P');

        var blacklisted = await Send(token, storeId, HttpMethod.Put, $"/api/v1/admin/members/{memberId}", new
        {
            name = "周会员",
            phone = "13600001001",
            gender = 1,
            status = "blacklist"
        });
        blacklisted.StatusCode.Should().Be(HttpStatusCode.OK);
        var denied = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/checkins", new { method = "qrcode", credential = member.GetProperty("qrCode").GetString() });
        denied.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var viewer = await Login("viewer01", "Passw0rd!");
        var forbidden = await Send(viewer.GetProperty("accessToken").GetString(), storeId, HttpMethod.Post, $"/api/v1/admin/members/{memberId}/merge", new { sourceId = memberId });
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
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

    private Task<HttpResponseMessage> SendRaw(string token, long storeId, string url, string json, string idempotencyKey)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.TryAddWithoutValidation("X-Store-Id", storeId.ToString());
        request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        return _client.SendAsync(request);
    }

    private Task<HttpResponseMessage> SendContent(string token, long storeId, string url, HttpContent content)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Headers.TryAddWithoutValidation("X-Store-Id", storeId.ToString());
        return _client.SendAsync(request);
    }

    private static long ReadLong(JsonElement element) =>
        element.ValueKind == JsonValueKind.String ? long.Parse(element.GetString()!) : element.GetInt64();

    private static async Task<JsonElement> ReadData(HttpResponseMessage response)
    {
        var json = await response.Content.ReadFromJsonAsync<JsonElement>();
        json.GetProperty("code").GetInt32().Should().Be(0, json.ToString());
        return json.GetProperty("data");
    }
}
