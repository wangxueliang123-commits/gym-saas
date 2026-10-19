using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Gym.Api.Tests;

public class CoreFlowTests : IClassFixture<GymApiFactory>
{
    private readonly HttpClient _client;

    public CoreFlowTests(GymApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Login_member_card_and_checkin_follow_the_documented_flow()
    {
        var anon = await _client.GetAsync("/api/v1/admin/members");
        anon.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ReadCode(anon)).Should().Be(40102);

        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var refresh = login.GetProperty("refreshToken").GetString();
        token.Should().NotBeNullOrWhiteSpace();
        login.GetProperty("expiresIn").GetInt32().Should().Be(7200);

        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        me.StatusCode.Should().Be(HttpStatusCode.OK);
        var meBody = await ReadData(me);
        var storeId = ReadLong(meBody.GetProperty("stores")[0].GetProperty("id"));
        meBody.GetProperty("permissions").EnumerateArray().Select(item => item.GetString()).Should().Contain("member:view");

        var refreshed = await Send(token, null, HttpMethod.Post, "/api/v1/auth/refresh", new { refreshToken = refresh });
        refreshed.StatusCode.Should().Be(HttpStatusCode.OK);
        var refreshedBody = await ReadData(refreshed);
        var frontToken = refreshedBody.GetProperty("accessToken").GetString()!;
        frontToken.Should().NotBe(token);
        var reused = await Send(token, null, HttpMethod.Post, "/api/v1/auth/refresh", new { refreshToken = refresh });
        reused.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ReadCode(reused)).Should().Be(40101);
        var missingName = await Send(frontToken, storeId, HttpMethod.Post, "/api/v1/admin/members", new { phone = "13800000000", gender = 1 });
        missingName.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadCode(missingName)).Should().Be(40001);

        var created = await Send(frontToken, storeId, HttpMethod.Post, "/api/v1/admin/members", new
        {
            name = "张三",
            phone = "13800000000",
            gender = 1,
            birthday = "1990-05-01",
            source = "walk_in"
        });
        created.StatusCode.Should().Be(HttpStatusCode.OK);
        var member = await ReadData(created);
        member.GetProperty("phone").GetString().Should().Be("138****0000");
        var memberId = ReadLong(member.GetProperty("id"));
        var qr = member.GetProperty("qrCode").GetString();

        var duplicate = await Send(frontToken, storeId, HttpMethod.Post, "/api/v1/admin/members", new { name = "李四", phone = "13800000000", gender = 2 });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(duplicate)).Should().Be(40905);

        var listed = await Send(frontToken, storeId, HttpMethod.Get, "/api/v1/admin/members?keyword=张三");
        (await ReadData(listed)).GetProperty("total").GetInt32().Should().BeGreaterThan(0);

        var wrongStore = await Send(frontToken, 999999, HttpMethod.Get, "/api/v1/admin/members");
        wrongStore.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadCode(wrongStore)).Should().Be(40301);

        var cardTypeResponse = await Send(frontToken, storeId, HttpMethod.Post, "/api/v1/admin/card-types", new
        {
            name = "十次卡",
            kind = "times",
            price = 100.00m,
            times = 1,
            validDays = 30,
            leaveDays = 0,
            sharedAcrossStores = false
        });
        cardTypeResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var cardTypeId = ReadLong((await ReadData(cardTypeResponse)).GetProperty("id"));

        var openBody = new
        {
            memberId,
            cardTypeId,
            activateMode = "immediate",
            salesId = (long?)null,
            couponId = (long?)null,
            payments = new[] { new { channel = "cash", amount = 100.00m } }
        };
        var missingKey = await Send(frontToken, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", openBody);
        missingKey.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadCode(missingKey)).Should().Be(40001);

        var idempotencyKey = Guid.NewGuid().ToString("N");
        var opened = await Send(frontToken, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", openBody, idempotencyKey);
        opened.StatusCode.Should().Be(HttpStatusCode.OK);
        var openedBody = await ReadData(opened);
        openedBody.GetProperty("payStatus").GetString().Should().Be("paid");
        var memberCardId = ReadLong(openedBody.GetProperty("memberCardId"));

        var replay = await Send(frontToken, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", openBody, idempotencyKey);
        replay.StatusCode.Should().Be(HttpStatusCode.OK);
        ReadLong((await ReadData(replay)).GetProperty("memberCardId")).Should().Be(memberCardId);

        var conflict = await Send(frontToken, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", new
        {
            memberId,
            cardTypeId,
            activateMode = "first_checkin",
            payments = new[] { new { channel = "wechat", amount = 100.00m } }
        }, idempotencyKey);
        conflict.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(conflict)).Should().Be(40904);

        var checkin = await Send(frontToken, storeId, HttpMethod.Post, "/api/v1/admin/checkins", new { method = "qrcode", credential = qr, deviceId = 31 });
        checkin.StatusCode.Should().Be(HttpStatusCode.OK);
        var checkinBody = await ReadData(checkin);
        checkinBody.GetProperty("memberName").GetString().Should().Be("张三");
        checkinBody.GetProperty("cardName").GetString().Should().Be("十次卡");
        checkinBody.GetProperty("openGate").GetBoolean().Should().BeTrue();
        checkinBody.GetProperty("remainTimes").GetInt32().Should().Be(0);

        var denied = await Send(frontToken, storeId, HttpMethod.Post, "/api/v1/admin/checkins", new { method = "qrcode", credential = qr });
        denied.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(denied)).Should().Be(40903);

        var viewerLogin = await Login("viewer01", "Passw0rd!");
        var forbidden = await Send(viewerLogin.GetProperty("accessToken").GetString(), storeId, HttpMethod.Post, "/api/v1/admin/members", new { name = "王五", phone = "13900000000", gender = 1 });
        forbidden.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadCode(forbidden)).Should().Be(40303);

        var stub = await Send(frontToken, storeId, HttpMethod.Get, "/api/v1/platform/tickets");
        stub.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(stub)).Should().Be(50100);

        var health = await _client.GetAsync("/health");
        health.StatusCode.Should().Be(HttpStatusCode.OK);

        var deleted = await Send(frontToken, storeId, HttpMethod.Delete, $"/api/v1/admin/members/{memberId}");
        deleted.StatusCode.Should().Be(HttpStatusCode.OK);
        var missing = await Send(frontToken, storeId, HttpMethod.Get, $"/api/v1/admin/members/{memberId}");
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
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
        json.GetProperty("code").GetInt32().Should().Be(0);
        json.GetProperty("traceId").GetString().Should().NotBeNullOrWhiteSpace();
        return json.GetProperty("data");
    }
}
