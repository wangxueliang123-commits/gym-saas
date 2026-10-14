using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Gym.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Gym.Api.Tests;

public class DeskConsumeTests : IClassFixture<GymApiFactory>
{
    private readonly GymApiFactory _factory;
    private readonly HttpClient _client;

    public DeskConsumeTests(GymApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task Front_desk_can_look_up_deduct_sell_and_void_same_day_consumption()
    {
        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        var storeId = ReadLong((await ReadData(me)).GetProperty("stores")[0].GetProperty("id"));
        var viewer = await Login("viewer01", "Passw0rd!");
        var viewerToken = viewer.GetProperty("accessToken").GetString()!;

        var denied = await Send(viewerToken, storeId, HttpMethod.Post, "/api/v1/admin/desk/times", new { memberCardId = 1, count = 1 }, "viewer-times");
        denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadCode(denied)).Should().Be(40303);
        var missingKey = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/desk/times", new { memberCardId = 1, count = 1 });
        missingKey.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var memberId = await CreateMember(token, storeId, "消费会员", "13600008111");
        var member = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/members/{memberId}"));
        var qr = member.GetProperty("qrCode").GetString()!;
        var timesType = await CreateCardType(token, storeId, "十次卡", "times", 100m, 10, 30, 5);
        var valueType = await CreateCardType(token, storeId, "储值卡", "stored_value", 200m, null, 30, 0);
        var timesCardId = await OpenCard(token, storeId, memberId, timesType, 100m, "desk-open-times");
        var valueCardId = await OpenCard(token, storeId, memberId, valueType, 200m, "desk-open-value");
        var cards = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-cards?memberId={memberId}"));
        var timesNo = cards.EnumerateArray().Single(item => ReadLong(item.GetProperty("id")) == timesCardId).GetProperty("cardNo").GetString()!;

        var byPhone = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/desk/lookup?q=13600008111"));
        byPhone.GetProperty("name").GetString().Should().Be("消费会员");
        byPhone.GetProperty("phone").GetString().Should().Contain("****");
        byPhone.GetProperty("cards").GetArrayLength().Should().Be(2);
        var byCard = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/desk/lookup?q={timesNo}"));
        ReadLong(byCard.GetProperty("matchedCardId")).Should().Be(timesCardId);
        var byQr = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/desk/lookup?q={qr}"));
        ReadLong(byQr.GetProperty("id")).Should().Be(memberId);

        var memberLogin = await _client.PostAsJsonAsync("/api/v1/member/auth/phone-login", new { tenantCode = "fitpro", phone = "13600008111", code = "000000" });
        var memberToken = (await ReadData(memberLogin)).GetProperty("accessToken").GetString()!;
        var entry = await ReadData(await Send(memberToken, storeId, HttpMethod.Get, "/api/v1/member/entry-code"));
        var code = entry.GetProperty("code").GetString()!;
        var byEntry = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/desk/lookup?q={code}"));
        ReadLong(byEntry.GetProperty("id")).Should().Be(memberId);

        var deducted = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/desk/times", new { memberCardId = timesCardId, count = 2, item = "团课", remark = "晚间" }, "desk-times-1"));
        deducted.GetProperty("orderType").GetString().Should().Be("consume_times");
        deducted.GetProperty("recognized").GetDecimal().Should().Be(20m);
        deducted.GetProperty("remark").GetString().Should().Contain("团课");
        deducted.GetProperty("lines")[0].GetProperty("qty").GetInt32().Should().Be(2);
        var again = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/desk/times", new { memberCardId = timesCardId, count = 2, item = "团课", remark = "晚间" }, "desk-times-1"));
        ReadLong(again.GetProperty("orderId")).Should().Be(ReadLong(deducted.GetProperty("orderId")));
        var afterTimes = await Card(token, storeId, memberId, timesCardId);
        afterTimes.GetProperty("remainTimes").GetInt32().Should().Be(8);

        var spent = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/desk/balance", new { memberCardId = valueCardId, amount = 30m, remark = "饮料" }, "desk-balance-1"));
        spent.GetProperty("orderType").GetString().Should().Be("consume_balance");
        spent.GetProperty("recognized").GetDecimal().Should().Be(30m);
        spent.GetProperty("payments")[0].GetProperty("channel").GetString().Should().Be("balance");
        (await Card(token, storeId, memberId, valueCardId)).GetProperty("balance").GetDecimal().Should().Be(170m);

        var product = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/products", new { name = "蛋白棒", price = 10m }));
        var productId = ReadLong(product.GetProperty("id"));
        await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/stock/in", new { productId, qty = 8 });
        var sold = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            memberId,
            remark = "前台",
            items = new[] { new { itemType = "product", itemId = productId, qty = 2, price = 1m } },
            payments = new[] { new { channel = "cash", amount = 20m } }
        }, "desk-sale-1"));
        sold.GetProperty("status").GetString().Should().Be("paid");
        var saleId = ReadLong(sold.GetProperty("orderId"));
        (await ProductStock(token, storeId, productId)).Should().Be(6);
        var points = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/points/ledgers?memberId={memberId}"));
        points.EnumerateArray().First().GetProperty("balance").GetInt32().Should().Be(20);

        var walkIn = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            items = new[] { new { itemType = "product", itemId = productId, qty = 1, price = 10m } },
            payments = new[] { new { channel = "wechat", amount = 6m }, new { channel = "alipay", amount = 4m } }
        }, "desk-walkin"));
        walkIn.GetProperty("status").GetString().Should().Be("paid");
        (await ProductStock(token, storeId, productId)).Should().Be(5);
        var walkInReceipt = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/desk/orders/{ReadLong(walkIn.GetProperty("orderId"))}/receipt"));
        walkInReceipt.GetProperty("memberName").GetString().Should().Be("散客");

        var coupon = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/coupons", new { name = "消费券", type = "cash", value = 3m, threshold = 0m }));
        await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/coupons/{ReadLong(coupon.GetProperty("id"))}/issue", new { memberIds = new[] { memberId } });
        var held = (await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-coupons?memberId={memberId}&status=unused"))).EnumerateArray().Single();
        var heldId = ReadLong(held.GetProperty("id"));
        var mixed = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            memberId,
            memberCouponId = heldId,
            items = new[] { new { itemType = "product", itemId = productId, qty = 1, price = 10m } },
            payments = new[] { new { channel = "balance", amount = 4m }, new { channel = "pos", amount = 3m } }
        }, "desk-mixed"));
        mixed.GetProperty("discountAmount").GetDecimal().Should().Be(3m);
        mixed.GetProperty("paidAmount").GetDecimal().Should().Be(7m);
        (await ProductStock(token, storeId, productId)).Should().Be(4);
        (await Card(token, storeId, memberId, valueCardId)).GetProperty("balance").GetDecimal().Should().Be(166m);

        var today = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/desk/today"));
        today.EnumerateArray().Should().Contain(item => ReadLong(item.GetProperty("orderId")) == ReadLong(deducted.GetProperty("orderId")) && item.GetProperty("canVoid").GetBoolean());

        var voidTimes = await ReadData(await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/desk/orders/{ReadLong(deducted.GetProperty("orderId"))}/void", new { reason = "点错" }, "void-times"));
        voidTimes.GetProperty("status").GetString().Should().Be("refunded");
        voidTimes.GetProperty("recognized").GetDecimal().Should().Be(0m);
        (await Card(token, storeId, memberId, timesCardId)).GetProperty("remainTimes").GetInt32().Should().Be(10);
        var voidAgain = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/desk/orders/{ReadLong(deducted.GetProperty("orderId"))}/void", new { reason = "再撤" }, "void-times-2");
        voidAgain.StatusCode.Should().Be(HttpStatusCode.Conflict);

        await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/desk/orders/{ReadLong(spent.GetProperty("orderId"))}/void", new { reason = "点错" }, "void-balance");
        (await Card(token, storeId, memberId, valueCardId)).GetProperty("balance").GetDecimal().Should().Be(196m);
        await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/desk/orders/{saleId}/void", new { reason = "退货" }, "void-sale");
        (await ProductStock(token, storeId, productId)).Should().Be(6);
        var ledgers = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/points/ledgers?memberId={memberId}"));
        ledgers.EnumerateArray().First().GetProperty("balance").GetInt32().Should().Be(7);
        await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/desk/orders/{ReadLong(mixed.GetProperty("orderId"))}/void", new { reason = "退货" }, "void-mixed");
        (await ProductStock(token, storeId, productId)).Should().Be(7);
        (await Card(token, storeId, memberId, valueCardId)).GetProperty("balance").GetDecimal().Should().Be(200m);
        (await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/points/ledgers?memberId={memberId}"))).EnumerateArray().First().GetProperty("balance").GetInt32().Should().Be(0);
        var restored = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-coupons?memberId={memberId}&status=unused"));
        restored.EnumerateArray().Should().Contain(item => ReadLong(item.GetProperty("id")) == heldId);

        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GymDbContext>();
            var old = await db.Orders.IgnoreQueryFilters().FirstAsync(item => item.Id == ReadLong(walkIn.GetProperty("orderId")));
            old.CreatedAt = DateTime.UtcNow.AddDays(-2);
            await db.SaveChangesAsync();
        }

        var late = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/desk/orders/{ReadLong(walkIn.GetProperty("orderId"))}/void", new { reason = "隔天" }, "void-late");
        late.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(late)).Should().Be(40900);

        await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/member-cards/{timesCardId}/leave", new { days = 1 }, "desk-leave");
        var onLeave = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/desk/lookup?q=13600008111"));
        onLeave.GetProperty("warnings").EnumerateArray().Select(item => item.GetString()).Should().Contain("请假中");
        var blocked = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/desk/times", new { memberCardId = timesCardId, count = 1 }, "desk-times-leave");
        blocked.StatusCode.Should().Be(HttpStatusCode.Conflict);

        await Send(token, storeId, HttpMethod.Put, $"/api/v1/admin/members/{memberId}", new { name = "消费会员", gender = 1, status = "blacklist" });
        var banned = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/desk/lookup?q=13600008111"));
        banned.GetProperty("warnings").EnumerateArray().Select(item => item.GetString()).Should().Contain("黑名单");
        var bannedSpend = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/desk/balance", new { memberCardId = valueCardId, amount = 1m }, "desk-banned");
        bannedSpend.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    private async Task<JsonElement> Card(string token, long storeId, long memberId, long cardId)
    {
        var cards = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/member-cards?memberId={memberId}"));
        return cards.EnumerateArray().Single(item => ReadLong(item.GetProperty("id")) == cardId);
    }

    private async Task<int> ProductStock(string token, long storeId, long productId)
    {
        var products = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/products"));
        return products.EnumerateArray().Single(item => ReadLong(item.GetProperty("id")) == productId).GetProperty("stock").GetInt32();
    }

    private async Task<long> CreateMember(string token, long storeId, string name, string phone)
    {
        var created = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/members", new { name, phone, gender = 1 });
        return ReadLong((await ReadData(created)).GetProperty("id"));
    }

    private async Task<long> CreateCardType(string token, long storeId, string name, string kind, decimal price, int? times, int validDays, int leaveDays)
    {
        var created = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/card-types", new
        {
            name,
            kind,
            price,
            times,
            validDays,
            leaveDays,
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
