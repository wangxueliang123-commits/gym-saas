using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;

namespace Gym.Api.Tests;

public class StaffReportsBatchTests : IClassFixture<GymApiFactory>
{
    private readonly HttpClient _client;

    public StaffReportsBatchTests(GymApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Staff_roles_commissions_contracts_reports_and_settings_cover_the_sixth_batch()
    {
        var login = await Login("frontdesk01", "Passw0rd!");
        var token = login.GetProperty("accessToken").GetString()!;
        var me = await Send(token, null, HttpMethod.Get, "/api/v1/auth/me");
        var storeId = ReadLong((await ReadData(me)).GetProperty("stores")[0].GetProperty("id"));

        var viewer = await Login("viewer01", "Passw0rd!");
        var viewerToken = viewer.GetProperty("accessToken").GetString()!;
        var denied = await Send(viewerToken, storeId, HttpMethod.Get, "/api/v1/admin/employees");
        denied.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReadCode(denied)).Should().Be(40303);
        var deniedReport = await Send(viewerToken, storeId, HttpMethod.Get, "/api/v1/admin/reports/dashboard");
        deniedReport.StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var employees = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/employees"));
        employees.EnumerateArray().Should().Contain(item => item.GetProperty("userName").GetString() == "frontdesk01");
        employees.EnumerateArray().Should().Contain(item => item.GetProperty("displayName").GetString() == "教练李明" && item.GetProperty("position").GetString() == "教练");
        var front = employees.EnumerateArray().Single(item => item.GetProperty("userName").GetString() == "frontdesk01");
        front.TryGetProperty("passwordHash", out _).Should().BeFalse();

        var role = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/roles", new { code = "shift_lead", name = "值班" }));
        var roleId = ReadLong(role.GetProperty("id"));
        var granted = await ReadData(await Send(token, storeId, HttpMethod.Put, $"/api/v1/admin/roles/{roleId}/permissions", new { permissionCodes = new[] { "member:view" } }));
        granted.GetProperty("permissionCodes").EnumerateArray().Select(item => item.GetString()).Should().Equal("member:view");
        var roles = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/roles"));
        roles.EnumerateArray().Single(item => item.GetProperty("code").GetString() == "shift_lead").GetProperty("permissionCodes").EnumerateArray().Single().GetString().Should().Be("member:view");
        var points = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/permissions"));
        points.EnumerateArray().Should().Contain(item => item.GetProperty("code").GetString() == "report:view");

        var createdEmployee = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/employees", new
        {
            userName = "shift01",
            displayName = "值班员",
            password = "Passw0rd!",
            position = "值班",
            hireDate = "2026-01-15",
            baseSalary = 4500m,
            roleId
        }));
        createdEmployee.GetProperty("userName").GetString().Should().Be("shift01");
        var listed = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/employees"));
        listed.EnumerateArray().Should().Contain(item => item.GetProperty("userName").GetString() == "shift01" && item.GetProperty("roleName").GetString() == "值班");
        var duplicate = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/employees", new
        {
            userName = "shift01",
            displayName = "重复",
            password = "Passw0rd!",
            position = "值班",
            baseSalary = 1m,
            roleId
        });
        duplicate.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(duplicate)).Should().Be(40900);

        await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/commission-rules", new { type = "card_rate", rate = 10m });
        var memberId = await CreateMember(token, storeId, "报表会员", "13600006111");
        var cardType = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/card-types", new
        {
            name = "报表次卡",
            kind = "times",
            price = 200.00m,
            times = 10,
            validDays = 30,
            leaveDays = 0,
            sharedAcrossStores = false
        }));
        var opened = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/member-cards", new
        {
            memberId,
            cardTypeId = ReadLong(cardType.GetProperty("id")),
            activateMode = "immediate",
            payments = new[] { new { channel = "cash", amount = 200.00m } }
        }, Guid.NewGuid().ToString("N"));
        opened.StatusCode.Should().Be(HttpStatusCode.OK);

        var month = ChinaMonth();
        var calculated = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/commissions/calculate", new { month }));
        calculated.GetProperty("count").GetInt32().Should().Be(1);
        calculated.GetProperty("total").GetDecimal().Should().Be(20m);
        var again = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/commissions/calculate", new { month }));
        again.GetProperty("count").GetInt32().Should().Be(1);
        again.GetProperty("total").GetDecimal().Should().Be(20m);
        var commissionRows = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/commissions?month={month}"));
        commissionRows.EnumerateArray().Should().ContainSingle(item => item.GetProperty("amount").GetDecimal() == 20m && item.GetProperty("employeeName").GetString() == "前台小王");

        var payroll = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/payrolls/generate", new { month }));
        payroll.EnumerateArray().Should().Contain(item => item.GetProperty("base").GetDecimal() == 5000m && item.GetProperty("commissionAmount").GetDecimal() == 20m && item.GetProperty("total").GetDecimal() == 5020m && item.GetProperty("status").GetString() == "draft");
        var secondPayroll = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/payrolls/generate", new { month });
        secondPayroll.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(secondPayroll)).Should().Be(40900);
        var locked = await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/commissions/calculate", new { month });
        locked.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var template = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/contract-templates", new { name = "入会协议", content = "会员同意场馆规则" }));
        var templateId = ReadLong(template.GetProperty("id"));
        var contract = await ReadData(await Send(token, storeId, HttpMethod.Post, "/api/v1/admin/contracts", new { memberId, templateId }));
        contract.GetProperty("status").GetString().Should().Be("draft");
        var contractId = ReadLong(contract.GetProperty("id"));
        var signed = await ReadData(await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/contracts/{contractId}/sign"));
        signed.GetProperty("status").GetString().Should().Be("signed");
        signed.GetProperty("fileUrl").GetString().Should().StartWith("stub-esign://");
        var detail = await ReadData(await Send(token, storeId, HttpMethod.Get, $"/api/v1/admin/contracts/{contractId}"));
        detail.GetProperty("fileUrl").GetString().Should().Be(signed.GetProperty("fileUrl").GetString());
        detail.GetProperty("memberName").GetString().Should().Be("报表会员");
        var signedAgain = await Send(token, storeId, HttpMethod.Post, $"/api/v1/admin/contracts/{contractId}/sign");
        signedAgain.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ReadCode(signedAgain)).Should().Be(40900);

        var dashboard = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/reports/dashboard"));
        dashboard.GetProperty("newMembers").GetInt32().Should().BeGreaterThanOrEqualTo(1);
        dashboard.GetProperty("received").GetDecimal().Should().BeGreaterThanOrEqualTo(200m);
        dashboard.GetProperty("activeCards").GetInt32().Should().BeGreaterThanOrEqualTo(1);
        var memberReport = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/reports/members"));
        memberReport.GetProperty("newMembers").GetInt32().Should().BeGreaterThanOrEqualTo(1);
        memberReport.GetProperty("active").GetInt32().Should().BeGreaterThanOrEqualTo(1);
        var cardReport = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/reports/cards"));
        cardReport.GetProperty("active").GetInt32().Should().BeGreaterThanOrEqualTo(1);
        var checkinReport = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/reports/checkins"));
        checkinReport.GetProperty("byHour").GetArrayLength().Should().Be(24);
        var classReport = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/reports/classes"));
        classReport.GetProperty("fillRate").GetDecimal().Should().BeGreaterThanOrEqualTo(0);
        var sales = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/reports/sales?groupBy=day"));
        sales.GetProperty("received").GetDecimal().Should().BeGreaterThanOrEqualTo(200m);
        var revenue = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/reports/revenue?groupBy=month"));
        revenue.GetProperty("received").GetDecimal().Should().BeGreaterThanOrEqualTo(200m);
        var stores = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/reports/stores"));
        stores.EnumerateArray().Should().Contain(item => item.GetProperty("name").GetString() == "旗舰店" && item.GetProperty("received").GetDecimal() >= 200m);

        var export = await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/reports/export?kind=members");
        export.StatusCode.Should().Be(HttpStatusCode.OK);
        export.Content.Headers.ContentType!.MediaType.Should().Be("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        var bytes = await export.Content.ReadAsByteArrayAsync();
        bytes[0].Should().Be((byte)'P');
        bytes[1].Should().Be((byte)'K');

        var renamed = await ReadData(await Send(token, storeId, HttpMethod.Put, "/api/v1/admin/settings/store", new
        {
            name = "旗舰店已改",
            address = "示例路 8 号",
            phone = "010-22223333",
            businessHours = "07:00-22:00"
        }));
        renamed.GetProperty("name").GetString().Should().Be("旗舰店已改");
        (await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/settings/store"))).GetProperty("name").GetString().Should().Be("旗舰店已改");

        var tenantSaved = await ReadData(await Send(token, storeId, HttpMethod.Put, "/api/v1/admin/settings/tenant", new { name = "FitPro 旗舰", contactPhone = "010-88886666" }));
        tenantSaved.GetProperty("contactPhone").GetString().Should().Be("010-88886666");
        tenantSaved.GetProperty("plan").GetString().Should().Be("pro");
        var tenant = await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/settings/tenant"));
        tenant.GetProperty("name").GetString().Should().Be("FitPro 旗舰");
        tenant.GetProperty("plan").GetString().Should().Be("pro");

        var rules = await ReadData(await Send(token, storeId, HttpMethod.Put, "/api/v1/admin/settings/rules", new
        {
            cancelLeadHours = 4,
            checkinLeadMinutes = 30,
            keepTimesOnNoShow = true,
            leaveMaxDays = 30
        }));
        rules.GetProperty("cancelLeadHours").GetInt32().Should().Be(4);
        (await ReadData(await Send(token, storeId, HttpMethod.Get, "/api/v1/admin/settings/rules"))).GetProperty("cancelLeadHours").GetInt32().Should().Be(4);

        var audit = await Send(token, storeId, HttpMethod.Get, "/api/v1/platform/tickets");
        audit.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(audit)).Should().Be(50100);
        var memberCoupons = await Send(token, storeId, HttpMethod.Get, "/api/v1/platform/announcements");
        memberCoupons.StatusCode.Should().Be(HttpStatusCode.NotImplemented);
        (await ReadCode(memberCoupons)).Should().Be(50100);
    }

    private static string ChinaMonth()
    {
        var china = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("Asia/Shanghai"));
        return china.ToString("yyyy-MM");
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
