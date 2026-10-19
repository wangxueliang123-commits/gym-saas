using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Gym.Api.Tests;

public class SqliteDecimalAggregationTests : IClassFixture<SqliteGymApiFactory>
{
    private readonly HttpClient _client;

    public SqliteDecimalAggregationTests(SqliteGymApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Daily_settlement_refunds_and_card_type_price_sort_run_on_sqlite()
    {
        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        var storeId = ReadLong((await ReadData(me)).GetProperty("stores")[0].GetProperty("id"));

        var emptyDay = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/settlements/daily");
        var emptyReport = await ReadData(emptyDay);
        emptyReport.GetProperty("received").GetDecimal().Should().Be(0);
        emptyReport.GetProperty("refunded").GetDecimal().Should().Be(0);
        emptyReport.GetProperty("recognized").GetDecimal().Should().Be(0);

        var member = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/members", new
        {
            name = "聚合会员",
            phone = "13600008001",
            gender = 1
        }));
        var memberId = ReadLong(member.GetProperty("id"));

        await CreateCardType(token, storeId, "贵卡", 180m);
        await CreateCardType(token, storeId, "便宜卡", 40m);
        var phoneLogin = await _client.PostAsJsonAsync("/api/v1/member/auth/phone-login", new
        {
            tenantCode = "fitpro",
            phone = "13600008001",
            code = "000000"
        });
        var memberToken = (await ReadData(phoneLogin)).GetProperty("accessToken").GetString()!;
        var types = await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/card-types"));
        var prices = types.EnumerateArray().Select(item => item.GetProperty("price").GetDecimal()).ToList();
        prices.Should().Equal(prices.OrderBy(price => price));
        prices.Should().ContainInOrder(40m, 180m);

        var cheapTypeId = ReadLong(types.EnumerateArray().Single(item => item.GetProperty("name").GetString() == "便宜卡").GetProperty("id"));
        var opened = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", new
        {
            memberId,
            cardTypeId = cheapTypeId,
            activateMode = "immediate",
            payments = new[] { new { channel = "cash", amount = 40m } }
        }, "sqlite-open-card"));
        var cardId = ReadLong(opened.GetProperty("memberCardId"));
        var orderId = ReadLong(opened.GetProperty("orderId"));

        var preview = await ReadData(await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{cardId}/refund/preview", idempotencyKey: "sqlite-preview"));
        preview.GetProperty("recognized").GetDecimal().Should().Be(0);
        preview.GetProperty("cardPrice").GetDecimal().Should().Be(40);

        var afterPay = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/settlements/daily"));
        afterPay.GetProperty("received").GetDecimal().Should().Be(40);
        afterPay.GetProperty("refunded").GetDecimal().Should().Be(0);

        var partial = await ReadData(await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/orders/{orderId}/refunds", new
        {
            amount = 15m,
            reason = "部分退款"
        }, "sqlite-refund-part"));
        partial.GetProperty("refundedAmount").GetDecimal().Should().Be(15);
        partial.GetProperty("refundableAmount").GetDecimal().Should().Be(25);

        var rest = await ReadData(await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/orders/{orderId}/refunds", new
        {
            amount = 25m,
            reason = "退清"
        }, "sqlite-refund-rest"));
        rest.GetProperty("orderStatus").GetString().Should().Be("refunded");
        rest.GetProperty("refundableAmount").GetDecimal().Should().Be(0);

        var afterRefund = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/settlements/daily"));
        afterRefund.GetProperty("received").GetDecimal().Should().Be(40);
        afterRefund.GetProperty("refunded").GetDecimal().Should().Be(40);
        afterRefund.GetProperty("net").GetDecimal().Should().Be(0);
    }

    private async Task CreateCardType(string token, long storeId, string name, decimal price)
    {
        var created = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/card-types", new
        {
            name,
            kind = "times",
            price,
            times = 10,
            validDays = 60,
            leaveDays = 0,
            sharedAcrossStores = false
        });
        created.StatusCode.Should().Be(HttpStatusCode.OK);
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

    private static async Task<JsonElement> ReadData(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, text);
        var json = JsonDocument.Parse(text).RootElement;
        json.GetProperty("code").GetInt32().Should().Be(0, text);
        return json.GetProperty("data");
    }
}
