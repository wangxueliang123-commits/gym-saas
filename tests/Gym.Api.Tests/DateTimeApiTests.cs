using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using FluentAssertions;

namespace Gym.Api.Tests;

public class DateTimeApiTests : IClassFixture<GymApiFactory>
{
    private static readonly Regex Offset = new(@"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:\d{2})$", RegexOptions.Compiled);
    private static readonly DateTime BeijingMidnightUtc = new(2026, 10, 13, 16, 0, 0, DateTimeKind.Utc);

    private readonly HttpClient _client;

    public DateTimeApiTests(GymApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Coupon_and_lead_times_are_stored_as_utc_and_returned_with_an_offset()
    {
        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        var storeId = ReadLong((await ReadData(me)).GetProperty("stores")[0].GetProperty("id"));

        var withOffset = await ReadData(await SendRaw(token, storeId, HttpMethod.Post, "/api/v1/admin/coupons", """
            {"name":"时区券","type":"cash","value":10,"threshold":0,"validFrom":"2026-10-14T00:00:00+08:00","validTo":"2026-11-01T00:00:00+08:00"}
            """));
        AssertInstant(withOffset, "validFrom");
        AssertInstant(withOffset, "validTo", new DateTime(2026, 10, 31, 16, 0, 0, DateTimeKind.Utc));

        var bare = await ReadData(await SendRaw(token, storeId, HttpMethod.Post, "/api/v1/admin/coupons", """
            {"name":"裸时间券","type":"cash","value":10,"threshold":0,"validFrom":"2026-10-14T00:00:00","validTo":"2026-11-01T00:00:00"}
            """));
        AssertInstant(bare, "validFrom");

        var listed = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/coupons"));
        var stored = listed.EnumerateArray().Single(item => item.GetProperty("name").GetString() == "时区券");
        AssertInstant(stored, "validFrom");

        var lead = await ReadData(await SendRaw(token, storeId, HttpMethod.Post, "/api/v1/admin/leads", """
            {"name":"时区线索","phone":"13600007021","nextFollowAt":"2026-10-14T00:00:00"}
            """));
        AssertInstant(lead, "nextFollowAt");
        Offset.IsMatch(lead.GetProperty("createdAt").GetString()!).Should().BeTrue();
        var leadId = ReadLong(lead.GetProperty("id"));

        var detail = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/leads/{leadId}"));
        AssertInstant(detail.GetProperty("lead"), "nextFollowAt");

        var follow = await ReadData(await SendRaw(token, storeId, HttpMethod.Post, $"/api/v1/admin/leads/{leadId}/follow-ups", """
            {"content":"已电话联系","method":"phone","nextFollowAt":"2026-10-14T00:00:00+08:00"}
            """));
        Offset.IsMatch(follow.GetProperty("followAt").GetString()!).Should().BeTrue();
        DateTimeOffset.Parse(follow.GetProperty("followAt").GetString()!).Offset.Should().Be(TimeSpan.Zero);

        var afterFollow = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/leads/{leadId}"));
        AssertInstant(afterFollow.GetProperty("lead"), "nextFollowAt");
        Offset.IsMatch(afterFollow.GetProperty("followUps")[0].GetProperty("followAt").GetString()!).Should().BeTrue();
    }

    private static void AssertInstant(JsonElement element, string name, DateTime? expected = null)
    {
        var text = element.GetProperty(name).GetString()!;
        Offset.IsMatch(text).Should().BeTrue(text);
        DateTimeOffset.Parse(text).UtcDateTime.Should().Be(expected ?? BeijingMidnightUtc);
    }

    private async Task<JsonElement> Login(string userName, string password)
    {
        var response = await _client.PostAsJsonAsync("/api/v1/auth/login", new { tenantCode = "fitpro", userName, password });
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        return await ReadData(response);
    }

    private Task<HttpResponseMessage> Send(string? token, long? storeId, HttpMethod method, string url) =>
        SendRaw(token, storeId, method, url, null);

    private Task<HttpResponseMessage> SendRaw(string? token, long? storeId, HttpMethod method, string url, string? json)
    {
        var request = new HttpRequestMessage(method, url);
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (storeId is not null)
            request.Headers.TryAddWithoutValidation("X-Store-Id", storeId.Value.ToString());
        if (json is not null)
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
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
