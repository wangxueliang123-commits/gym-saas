using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Gym.Desktop.Services;

public sealed class DeskApiException : Exception
{
    public DeskApiException(int status, string message) : base(message) => Status = status;
    public int Status { get; }
}

public sealed record DeskCheckinResult(long CheckinId, string MemberName, string CardName, bool OpenGate);

public sealed record DeskSaleResult(string OrderId, string OrderNo, decimal Paid);

public sealed class FrontDeskClient
{
    private readonly HttpClient _http;

    public FrontDeskClient(HttpClient? http = null)
    {
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
    }

    public string BaseUrl { get; set; } = "http://localhost:5080";
    public string? Token { get; private set; }
    public long StoreId { get; private set; }
    public string? DisplayName { get; private set; }

    public async Task LoginAsync(string tenantCode, string userName, string password, CancellationToken cancellationToken = default)
    {
        var login = await PostAsync("/api/v1/auth/login", new { tenantCode, userName, password }, cancellationToken);
        Token = Required(login, "accessToken");
        var me = await GetAsync("/api/v1/auth/me", cancellationToken);
        DisplayName = me.TryGetProperty("displayName", out var name) && name.ValueKind == JsonValueKind.String ? name.GetString() : userName;
        if (me.TryGetProperty("stores", out var stores) && stores.GetArrayLength() > 0)
            StoreId = ReadLong(stores[0].GetProperty("id"));
    }

    public async Task<DeskCheckinResult> CheckinAsync(string method, string credential, CancellationToken cancellationToken = default)
    {
        var data = await PostAsync("/api/v1/admin/checkins", new { method, credential }, cancellationToken);
        return new DeskCheckinResult(ReadLong(data.GetProperty("checkinId")), data.GetProperty("memberName").GetString() ?? "", data.GetProperty("cardName").GetString() ?? "", data.GetProperty("openGate").GetBoolean());
    }

    public async Task<int> LiveAsync(CancellationToken cancellationToken = default)
    {
        var data = await GetAsync("/api/v1/admin/checkins/stats/live", cancellationToken);
        return data.GetProperty("inGym").GetInt32();
    }

    public async Task<DeskSaleResult> OpenCardAsync(long memberId, long cardTypeId, string activateMode, decimal amount, long? couponId, CancellationToken cancellationToken = default)
    {
        var payments = amount > 0 ? new[] { new { channel = "cash", amount } } : Array.Empty<object>();
        var data = await PostAsync("/api/v1/admin/member-cards", new { memberId, cardTypeId, activateMode, couponId, payments }, cancellationToken, Guid.NewGuid().ToString("N"));
        return new DeskSaleResult(ReadLong(data.GetProperty("memberCardId")).ToString(), data.GetProperty("orderId").ToString(), amount);
    }

    public async Task<DeskSaleResult> RenewAsync(long memberCardId, decimal amount, CancellationToken cancellationToken = default)
    {
        var data = await PostAsync($"/api/v1/admin/member-cards/{memberCardId}/renew", new { payments = new[] { new { channel = "cash", amount } } }, cancellationToken, Guid.NewGuid().ToString("N"));
        return new DeskSaleResult(memberCardId.ToString(), data.GetProperty("orderId").ToString(), amount);
    }

    public async Task<DeskSaleResult> SellAsync(string name, decimal price, int qty, CancellationToken cancellationToken = default)
    {
        var amount = price * qty;
        var data = await PostAsync("/api/v1/admin/pos/checkout", new
        {
            items = new[] { new { itemType = "retail", qty, price } },
            payments = new[] { new { channel = "cash", amount } },
            remark = name
        }, cancellationToken, Guid.NewGuid().ToString("N"));
        return new DeskSaleResult(ReadLong(data.GetProperty("orderId")).ToString(), data.GetProperty("orderNo").GetString() ?? "", data.GetProperty("paidAmount").GetDecimal());
    }

    private async Task<JsonElement> GetAsync(string path, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Combine(path));
        return await SendAsync(request, cancellationToken);
    }

    private async Task<JsonElement> PostAsync(string path, object body, CancellationToken cancellationToken, string? idempotencyKey = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Combine(path)) { Content = JsonContent.Create(body) };
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        return await SendAsync(request, cancellationToken);
    }

    private async Task<JsonElement> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(Token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        if (StoreId > 0)
            request.Headers.TryAddWithoutValidation("X-Store-Id", StoreId.ToString());
        HttpResponseMessage response;
        try
        {
            response = await _http.SendAsync(request, cancellationToken);
        }
        catch (HttpRequestException)
        {
            throw;
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException("连接超时", ex);
        }

        var json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: cancellationToken);
        var code = json.TryGetProperty("code", out var codeValue) ? codeValue.GetInt32() : (int)response.StatusCode;
        if (!response.IsSuccessStatusCode || code != 0)
        {
            var message = json.TryGetProperty("message", out var messageValue) ? messageValue.GetString() : response.ReasonPhrase;
            throw new DeskApiException((int)response.StatusCode, string.IsNullOrWhiteSpace(message) ? "请求失败" : message);
        }

        return json.GetProperty("data");
    }

    private string Combine(string path) => BaseUrl.TrimEnd('/') + path;

    private static string Required(JsonElement element, string name) =>
        element.GetProperty(name).GetString() ?? throw new DeskApiException(500, "响应缺少 " + name);

    private static long ReadLong(JsonElement element) =>
        element.ValueKind == JsonValueKind.String ? long.Parse(element.GetString()!) : element.GetInt64();
}

public sealed class CheckinWorkflow
{
    private readonly IGateDevice _gate;
    private readonly OfflineCheckinStore _offline;

    public CheckinWorkflow(IGateDevice gate, OfflineCheckinStore offline)
    {
        _gate = gate;
        _offline = offline;
    }

    public async Task<(bool Queued, DeskCheckinResult? Result)> CheckinAsync(
        Func<CancellationToken, Task<DeskCheckinResult>> online,
        string method,
        string credential,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await online(cancellationToken);
            if (result.OpenGate)
                await _gate.OpenAsync(cancellationToken);
            return (false, result);
        }
        catch (HttpRequestException)
        {
            _offline.Enqueue(new OfflineCheckin(Guid.NewGuid().ToString("N"), method, credential, DateTime.UtcNow));
            return (true, null);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _offline.Enqueue(new OfflineCheckin(Guid.NewGuid().ToString("N"), method, credential, DateTime.UtcNow));
            return (true, null);
        }
    }
}
