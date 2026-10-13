using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Gym.Shared;

namespace Gym.Api.Tests;

public class OpsBatchTests : IClassFixture<GymApiFactory>
{
    private readonly HttpClient _client;

    public OpsBatchTests(GymApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Lockers_venues_devices_and_stock_cover_the_fourth_batch()
    {
        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        var storeId = ReadLong((await ReadData(me)).GetProperty("stores")[0].GetProperty("id"));

        var viewer = await Login("viewer01", "Passw0rd!");
        var denied = await Send(viewer.GetProperty("accessToken").GetString(), storeId, HttpMethod.Get, "/api/v1/admin/products");
        denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadCode(denied)).Should().Be(40303);

        var locker = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/lockers", new { no = "A01" });
        var lockerBody = await ReadData(locker);
        lockerBody.GetProperty("status").GetString().Should().Be("idle");
        var lockerId = ReadLong(lockerBody.GetProperty("id"));
        var duplicateLocker = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/lockers", new { no = "A01" });
        duplicateLocker.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(duplicateLocker)).Should().Be(40900);

        var member = await CreateMember(token, storeId, "租柜会员", "13700007001");
        var rented = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/locker-rentals", new { lockerId, memberId = member });
        var rentalBody = await ReadData(rented);
        rentalBody.GetProperty("memberName").GetString().Should().Be("租柜会员");
        var rentalId = ReadLong(rentalBody.GetProperty("id"));
        var occupied = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/lockers");
        (await ReadData(occupied)).EnumerateArray().Single(item => ReadLong(item.GetProperty("id")) == lockerId).GetProperty("status").GetString().Should().Be("occupied");
        var secondRent = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/locker-rentals", new { lockerId, memberId = member });
        secondRent.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(secondRent)).Should().Be(40900);

        var released = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/locker-rentals/{rentalId}/release");
        (await ReadData(released)).GetProperty("endAt").ValueKind.Should().NotBe(JsonValueKind.Null);
        var idle = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/lockers");
        (await ReadData(idle)).EnumerateArray().Single(item => ReadLong(item.GetProperty("id")) == lockerId).GetProperty("status").GetString().Should().Be("idle");

        var other = await CreateMember(token, storeId, "自动分配", "13700007002");
        var assigned = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/lockers/assign", new { memberId = other });
        ReadLong((await ReadData(assigned)).GetProperty("lockerId")).Should().Be(lockerId);

        var venue = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/venues", new { name = "羽毛球馆", hourlyPrice = 60m });
        var venueId = ReadLong((await ReadData(venue)).GetProperty("id"));
        var start = DateTime.UtcNow.AddDays(2);
        var end = start.AddHours(2);
        var booked = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/venue-bookings", new
        {
            venueId,
            memberId = member,
            startAt = start,
            endAt = end,
            payments = new[] { new { channel = "cash", amount = 120m } }
        });
        var bookedBody = await ReadData(booked);
        bookedBody.GetProperty("booking").GetProperty("amount").GetDecimal().Should().Be(120m);
        bookedBody.GetProperty("booking").GetProperty("status").GetString().Should().Be("booked");
        ReadLong(bookedBody.GetProperty("orderId")).Should().BeGreaterThan(0);
        var bookingId = ReadLong(bookedBody.GetProperty("booking").GetProperty("id"));
        var overlap = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/venue-bookings", new
        {
            venueId,
            startAt = start.AddHours(1),
            endAt = end.AddHours(1),
            payments = new[] { new { channel = "cash", amount = 120m } }
        });
        overlap.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(overlap)).Should().Be(40900);
        var cancelled = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/venue-bookings/{bookingId}/cancel");
        (await ReadData(cancelled)).GetProperty("status").GetString().Should().Be("cancelled");

        var product = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/products", new { name = "矿泉水", price = 5m });
        var productBody = await ReadData(product);
        productBody.GetProperty("stock").GetInt32().Should().Be(0);
        var productId = ReadLong(productBody.GetProperty("id"));
        var stockIn = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/stock/in", new { productId, qty = 10 });
        (await ReadData(stockIn)).GetProperty("stock").GetInt32().Should().Be(10);
        var stockOut = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/stock/out", new { productId, qty = 3 });
        (await ReadData(stockOut)).GetProperty("stock").GetInt32().Should().Be(7);
        var stockCheck = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/stock/check", new { productId, qty = 4 });
        var checkedBody = await ReadData(stockCheck);
        checkedBody.GetProperty("stock").GetInt32().Should().Be(4);
        checkedBody.GetProperty("lowStock").GetBoolean().Should().BeTrue();
        var shortStock = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/stock/out", new { productId, qty = 9 });
        shortStock.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(shortStock)).Should().Be(40900);

        var underpaid = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            items = new[] { new { itemType = "product", itemId = productId, qty = 1, price = 1m } },
            payments = new[] { new { channel = "cash", amount = 1m } }
        }, "ops-pos-short");
        underpaid.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await ReadCode(underpaid)).Should().Be(40001);

        var sold = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/pos/checkout", new
        {
            items = new[] { new { itemType = "product", itemId = productId, qty = 2, price = 1m } },
            payments = new[] { new { channel = "cash", amount = 10m } }
        }, "ops-pos-product");
        var soldBody = await ReadData(sold);
        soldBody.GetProperty("status").GetString().Should().Be("paid");
        var products = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/products");
        (await ReadData(products)).EnumerateArray().Single(item => ReadLong(item.GetProperty("id")) == productId).GetProperty("stock").GetInt32().Should().Be(2);

        var device = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/devices", new { type = "gate", brand = "演示闸机", ip = "10.0.0.8" });
        var deviceBody = await ReadData(device);
        var deviceId = ReadLong(deviceBody.GetProperty("id"));
        var secret = deviceBody.GetProperty("secret").GetString();
        secret.Should().NotBeNullOrWhiteSpace();
        var listedDevices = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/devices");
        var listedDevice = (await ReadData(listedDevices)).EnumerateArray().Single(item => ReadLong(item.GetProperty("id")) == deviceId);
        listedDevice.GetProperty("hasSecret").GetBoolean().Should().BeTrue();
        listedDevice.GetProperty("secret").ValueKind.Should().Be(JsonValueKind.Null);

        var heartbeat = await Device(HttpMethod.Post, "/api/v1/device/heartbeat", deviceId, secret!);
        (await ReadData(heartbeat)).GetProperty("status").GetString().Should().Be("online");
        var opened = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/devices/{deviceId}/open");
        (await ReadData(opened)).GetProperty("accepted").GetBoolean().Should().BeTrue();
        var synced = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/devices/{deviceId}/sync-faces");
        (await ReadData(synced)).GetProperty("accepted").GetBoolean().Should().BeTrue();

        var periodType = await CreateCardType(token, storeId, "门禁月卡", "period", 200m, null, 30);
        await OpenCard(token, storeId, member, periodType, 200m, "ops-open-period");
        var memberDetail = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/members/{member}");
        var qr = (await ReadData(memberDetail)).GetProperty("qrCode").GetString()!;
        var verified = await Device(HttpMethod.Post, "/api/v1/device/verify", deviceId, secret!, new { method = "qrcode", credential = qr });
        var verifiedBody = await ReadData(verified);
        verifiedBody.GetProperty("openGate").GetBoolean().Should().BeTrue();
        var checkinId = ReadLong(verifiedBody.GetProperty("checkinId"));
        var bad = await Device(HttpMethod.Post, "/api/v1/device/verify", deviceId, "not-the-secret", new { method = "qrcode", credential = qr });
        bad.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await ReadCode(bad)).Should().Be(40102);

        var left = await Device(HttpMethod.Post, "/api/v1/device/events", deviceId, secret!, new { direction = "out", checkinId });
        var leftBody = await ReadData(left);
        leftBody.GetProperty("accepted").GetBoolean().Should().BeTrue();
        ReadLong(leftBody.GetProperty("checkinId")).Should().Be(checkinId);
        var checkins = await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/checkins?memberId={member}");
        (await ReadData(checkins)).GetProperty("items").EnumerateArray().Single(item => ReadLong(item.GetProperty("id")) == checkinId).GetProperty("checkoutAt").ValueKind.Should().NotBe(JsonValueKind.Null);

        var faces = await Device(HttpMethod.Get, "/api/v1/device/faces/sync", deviceId, secret!);
        (await ReadData(faces)).EnumerateArray().Should().Contain(item => item.GetProperty("name").GetString() == "租柜会员");

        var coupons = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/employees");
        coupons.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(coupons)).Should().Be(50100);
        var contracts = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/contract-templates");
        contracts.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(contracts)).Should().Be(50100);
    }

    private Task<HttpResponseMessage> Device(HttpMethod method, string url, long deviceId, string secret, object? body = null)
    {
        var unix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var request = new HttpRequestMessage(method, url);
        request.Headers.TryAddWithoutValidation("X-Device-Id", deviceId.ToString());
        request.Headers.TryAddWithoutValidation("X-Device-Timestamp", unix.ToString());
        request.Headers.TryAddWithoutValidation("X-Device-Signature", DeviceSignature.Sign(secret, deviceId, unix));
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return _client.SendAsync(request);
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
        (await ReadData(opened)).GetProperty("memberCardId").GetString().Should().NotBeNullOrWhiteSpace();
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
