using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Gym.Api.Tests;

public class SalesFinanceBatchTests : IClassFixture<GymApiFactory>
{
    private readonly HttpClient _client;

    public SalesFinanceBatchTests(GymApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Leads_orders_and_finance_cover_the_third_batch()
    {
        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        var storeId = ReadLong((await ReadData(me)).GetProperty("stores")[0].GetProperty("id"));

        var viewer = await Login("viewer01", "Passw0rd!");
        var denied = await Send(viewer.GetProperty("accessToken").GetString(), storeId, HttpMethod.Get, "/api/v1/admin/leads");
        denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadCode(denied)).Should().Be(40303);

        var created = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/leads", new
        {
            name = "李线索",
            phone = "13700005001",
            source = "walk_in"
        });
        var leadId = ReadLong((await ReadData(created)).GetProperty("id"));

        var listed = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/leads?keyword=李线索");
        var listedLead = (await ReadData(listed)).GetProperty("items").EnumerateArray().Single();
        listedLead.GetProperty("phone").GetString().Should().Be("137****5001");
        listedLead.GetProperty("stage").GetString().Should().Be("new");

        var duplicateLead = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/leads", new
        {
            name = "重复线索",
            phone = "13700005001",
            source = "walk_in"
        });
        duplicateLead.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(duplicateLead)).Should().Be(40905);

        var followed = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/leads/{leadId}/follow-ups", new
        {
            content = "已电话沟通",
            method = "phone"
        });
        (await ReadData(followed)).GetProperty("content").GetString().Should().Be("已电话沟通");
        var afterFollow = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/leads/{leadId}");
        (await ReadData(afterFollow)).GetProperty("lead").GetProperty("stage").GetString().Should().Be("following");

        var funnel = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/leads/funnel");
        (await ReadData(funnel)).EnumerateArray().Single(item => item.GetProperty("stage").GetString() == "following").GetProperty("count").GetInt32().Should().BeGreaterThanOrEqualTo(1);

        var owners = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/leads/owners");
        var ownerId = ReadLong((await ReadData(owners))[0].GetProperty("id"));
        var assigned = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/leads/{leadId}/assign", new { ownerId });
        ReadLong((await ReadData(assigned)).GetProperty("ownerId")).Should().Be(ownerId);

        var converted = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/leads/{leadId}/convert");
        var memberId = ReadLong((await ReadData(converted)).GetProperty("memberId"));
        var member = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/members/{memberId}");
        (await ReadData(member)).GetProperty("name").GetString().Should().Be("李线索");

        var second = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/leads", new
        {
            name = "公海线索",
            phone = "13700005002",
            source = "referral"
        });
        var secondId = ReadLong((await ReadData(second)).GetProperty("id"));
        await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/leads/{secondId}/assign", new { ownerId });
        var pooled = await Send(token, storeId, HttpMethod.Put, $"/api/v1/admin/leads/{secondId}", new
        {
            name = "公海线索",
            phone = "137****5002",
            source = "referral",
            stage = "pool"
        });
        var pooledBody = await ReadData(pooled);
        pooledBody.GetProperty("stage").GetString().Should().Be("pool");
        pooledBody.GetProperty("ownerId").ValueKind.Should().Be(JsonValueKind.Null);
        pooledBody.GetProperty("phone").GetString().Should().Be("137****5002");

        var buyer = await CreateMember(token, storeId, "购卡会员", "13700005003");
        var timesTypeId = await CreateCardType(token, storeId, "百元次卡", "times", 100m, 10, 60);
        var opened = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", new
        {
            memberId = buyer,
            cardTypeId = timesTypeId,
            activateMode = "immediate",
            payments = new[]
            {
                new { channel = "wechat", amount = 60m },
                new { channel = "cash", amount = 40m }
            }
        }, "sales-open-mixed");
        var openedBody = await ReadData(opened);
        var mixedOrderId = ReadLong(openedBody.GetProperty("orderId"));
        var timesCardId = ReadLong(openedBody.GetProperty("memberCardId"));
        var mixed = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/orders/{mixedOrderId}");
        var mixedBody = await ReadData(mixed);
        mixedBody.GetProperty("payments").GetArrayLength().Should().Be(2);
        mixedBody.GetProperty("order").GetProperty("status").GetString().Should().Be("paid");

        var retail = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            memberId = buyer,
            items = new[] { new { itemType = "retail", qty = 1, price = 30m } },
            payments = new[]
            {
                new { channel = "cash", amount = 20m },
                new { channel = "wechat", amount = 10m }
            }
        }, "sales-pos-paid");
        (await ReadData(retail)).GetProperty("status").GetString().Should().Be("paid");

        var partial = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            memberId = buyer,
            items = new[] { new { itemType = "retail", qty = 1, price = 50m } },
            payments = new[] { new { channel = "cash", amount = 20m } }
        }, "sales-pos-partial");
        var partialBody = await ReadData(partial);
        partialBody.GetProperty("status").GetString().Should().Be("pending");
        var partialOrderId = ReadLong(partialBody.GetProperty("orderId"));
        var topped = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/orders/{partialOrderId}/pay", new
        {
            payments = new[] { new { channel = "wechat", amount = 30m } }
        }, "sales-pay-rest");
        (await ReadData(topped)).GetProperty("order").GetProperty("status").GetString().Should().Be("paid");
        var extra = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/orders/{partialOrderId}/pay", new
        {
            payments = new[] { new { channel = "cash", amount = 1m } }
        }, "sales-pay-extra");
        extra.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(extra)).Should().Be(40900);

        var saver = await CreateMember(token, storeId, "储值会员", "13700005004");
        var storedTypeId = await CreateCardType(token, storeId, "储值八十", "stored_value", 80m, null, 365);
        var storedCardId = await OpenCard(token, storeId, saver, storedTypeId, 80m, "sales-open-balance");
        (await Balance(token, storeId, storedCardId)).Should().Be(80m);
        var spent = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            memberId = saver,
            items = new[] { new { itemType = "retail", qty = 1, price = 30m } },
            payments = new[] { new { channel = "balance", amount = 30m } }
        }, "sales-pos-balance");
        var spentOrderId = ReadLong((await ReadData(spent)).GetProperty("orderId"));
        (await Balance(token, storeId, storedCardId)).Should().Be(50m);
        var spentDetail = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/orders/{spentOrderId}");
        var balancePaymentId = ReadLong((await ReadData(spentDetail)).GetProperty("payments").EnumerateArray().Single().GetProperty("id"));
        var restored = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/orders/{spentOrderId}/refunds", new
        {
            amount = 30m,
            reason = "退回储值",
            paymentId = balancePaymentId
        }, "sales-refund-balance");
        var restoredBody = await ReadData(restored);
        restoredBody.GetProperty("orderStatus").GetString().Should().Be("refunded");
        restoredBody.GetProperty("refundableAmount").GetDecimal().Should().Be(0);
        (await Balance(token, storeId, storedCardId)).Should().Be(80m);

        var firstRefund = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/orders/{mixedOrderId}/refunds", new
        {
            amount = 40m,
            reason = "部分退款"
        }, "sales-refund-part");
        (await ReadData(firstRefund)).GetProperty("orderStatus").GetString().Should().Be("paid");
        var secondRefund = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/orders/{mixedOrderId}/refunds", new
        {
            amount = 60m,
            reason = "退清"
        }, "sales-refund-rest");
        var secondRefundBody = await ReadData(secondRefund);
        secondRefundBody.GetProperty("orderStatus").GetString().Should().Be("refunded");
        secondRefundBody.GetProperty("refundableAmount").GetDecimal().Should().Be(0);
        var cardAfterRefund = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-cards/{timesCardId}");
        (await ReadData(cardAfterRefund)).GetProperty("card").GetProperty("status").GetString().Should().Be("active");

        var day = ChinaToday();
        var revenue = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/finance/revenue?from={day}&to={day}");
        (await ReadData(revenue)).GetProperty("received").GetDecimal().Should().BeGreaterThan(0);
        var deferred = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/finance/deferred-revenue");
        (await ReadData(deferred)).GetProperty("deferred").GetDecimal().Should().BeGreaterThan(0);

        var beforeSettle = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/settlements/daily?date={day}");
        (await ReadData(beforeSettle)).GetProperty("submitted").GetBoolean().Should().BeFalse();
        var settled = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/settlements/daily", new
        {
            date = day,
            note = "晚班交接"
        });
        var settledBody = await ReadData(settled);
        settledBody.GetProperty("submitted").GetBoolean().Should().BeTrue();
        settledBody.GetProperty("note").GetString().Should().Be("晚班交接");
        settledBody.GetProperty("received").GetDecimal().Should().BeGreaterThan(0);
        var again = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/settlements/daily", new
        {
            date = day,
            note = "重复"
        });
        again.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(again)).Should().Be(40900);

        var invoice = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/invoices", new { });
        invoice.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        var invoiceJson = await invoice.Content.ReadFromJsonAsync<JsonElement>();
        invoiceJson.GetProperty("code").GetInt32().Should().Be(50100);
        invoiceJson.GetProperty("message").GetString().Should().Contain("发票");

        var coupons = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/audit-logs");
        coupons.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(coupons)).Should().Be(50100);
    }

    private static string ChinaToday()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai");
        return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, zone).ToString("yyyy-MM-dd");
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

    private async Task<decimal> Balance(string token, long storeId, long cardId)
    {
        var response = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-cards/{cardId}");
        return (await ReadData(response)).GetProperty("card").GetProperty("balance").GetDecimal();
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
