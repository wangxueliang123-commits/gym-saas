using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Gym.Desktop.Services;

namespace Gym.Desktop;

public partial class MainWindowViewModel : ObservableObject
{
    private readonly FrontDeskClient _api = new();
    private readonly SimulatedGate _gate = new();
    private readonly SimulatedCardReader _reader = new();
    private readonly SimulatedReceiptPrinter _printer = new();
    private readonly OfflineCheckinStore _offline;
    private readonly CheckinWorkflow _workflow;

    public MainWindowViewModel()
    {
        var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GymDesktop");
        _offline = new OfflineCheckinStore(Path.Combine(folder, "offline-checkins.json"));
        _workflow = new CheckinWorkflow(_gate, _offline);
        _reader.Scanned += (_, value) => _ = CheckinFromReader(value);
        OfflinePending = _offline.Load().Count;
    }

    public ObservableCollection<string> Methods { get; } = new(["qrcode", "card", "manual"]);

    [ObservableProperty] private string _apiBase = "http://localhost:5080";
    [ObservableProperty] private string _tenantCode = "fitpro";
    [ObservableProperty] private string _userName = "frontdesk01";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _status = "登录后可签到、开卡、续费和收银。断网时签到会进入离线队列。";
    [ObservableProperty] private bool _isLoggedIn;
    [ObservableProperty] private string _credential = "";
    [ObservableProperty] private string _method = "qrcode";
    [ObservableProperty] private int _liveCount;
    [ObservableProperty] private string _memberId = "";
    [ObservableProperty] private string _cardTypeId = "";
    [ObservableProperty] private decimal _cardPrice;
    [ObservableProperty] private string _activateMode = "immediate";
    [ObservableProperty] private string _renewCardId = "";
    [ObservableProperty] private decimal _renewAmount;
    [ObservableProperty] private string _saleName = "前台零售";
    [ObservableProperty] private decimal _salePrice;
    [ObservableProperty] private int _saleQty = 1;
    [ObservableProperty] private string _receipt = "";
    [ObservableProperty] private int _offlinePending;
    [ObservableProperty] private int _gateOpens;
    [ObservableProperty] private string _displayName = "";

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Password))
        {
            Status = "请输入账号和密码";
            return;
        }

        try
        {
            _api.BaseUrl = ApiBase.Trim();
            await _api.LoginAsync(TenantCode.Trim(), UserName.Trim(), Password);
            IsLoggedIn = true;
            DisplayName = _api.DisplayName ?? UserName;
            Status = $"已登录 {DisplayName}";
            await RefreshLiveAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or DeskApiException or TaskCanceledException)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private Task SubmitCredentialAsync()
    {
        _reader.SimulateInput(Credential);
        return Task.CompletedTask;
    }

    private async Task CheckinFromReader(string value)
    {
        Credential = value;
        var (queued, result) = await _workflow.CheckinAsync(ct => _api.CheckinAsync(Method, value, ct), Method, value);
        GateOpens = _gate.OpenCount;
        OfflinePending = _offline.Load().Count;
        if (queued)
        {
            Status = "网络不可用，已记入离线签到队列";
            return;
        }

        Status = $"{result!.MemberName} 已入场，{result.CardName}";
        await RefreshLiveAsync();
    }

    [RelayCommand]
    private async Task SyncAsync()
    {
        var synced = await OfflineCheckinSync.PushAsync(_offline, async (item, ct) =>
        {
            var result = await _api.CheckinAsync(item.Method, item.Credential, ct);
            if (result.OpenGate)
                await _gate.OpenAsync(ct);
        });
        OfflinePending = _offline.Load().Count;
        GateOpens = _gate.OpenCount;
        Status = synced > 0 ? $"已同步 {synced} 条离线签到" : "没有需要同步的离线签到，或服务器仍不可用";
        if (IsLoggedIn)
            await RefreshLiveAsync();
    }

    [RelayCommand]
    private async Task RefreshLiveAsync()
    {
        try
        {
            LiveCount = await _api.LiveAsync();
        }
        catch (Exception ex) when (ex is HttpRequestException or DeskApiException or TaskCanceledException)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task OpenCardAsync()
    {
        if (!long.TryParse(MemberId, out var memberId) || !long.TryParse(CardTypeId, out var cardTypeId))
        {
            Status = "请填写会员 ID 和卡种 ID";
            return;
        }

        try
        {
            var sale = await _api.OpenCardAsync(memberId, cardTypeId, ActivateMode, CardPrice, null);
            await PrintSale("开卡", sale, CardPrice);
        }
        catch (Exception ex) when (ex is HttpRequestException or DeskApiException or TaskCanceledException)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task RenewAsync()
    {
        if (!long.TryParse(RenewCardId, out var cardId))
        {
            Status = "请填写持卡 ID";
            return;
        }

        try
        {
            var sale = await _api.RenewAsync(cardId, RenewAmount);
            await PrintSale("续费", sale, RenewAmount);
        }
        catch (Exception ex) when (ex is HttpRequestException or DeskApiException or TaskCanceledException)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task SellAsync()
    {
        try
        {
            var sale = await _api.SellAsync(SaleName, SalePrice, SaleQty < 1 ? 1 : SaleQty);
            await PrintSale(SaleName, sale, sale.Paid);
        }
        catch (Exception ex) when (ex is HttpRequestException or DeskApiException or TaskCanceledException)
        {
            Status = ex.Message;
        }
    }

    private async Task PrintSale(string title, DeskSaleResult sale, decimal paid)
    {
        var text = ReceiptFormatter.Format(new ReceiptDocument(
            "健身房前台",
            title,
            sale.OrderNo,
            DateTime.Now,
            [new ReceiptLine(title, 1, paid)],
            paid,
            "现金"));
        await _printer.PrintAsync(text);
        Receipt = _printer.LastReceipt ?? text;
        Status = $"{title}完成，小票已发送到模拟打印机";
    }
}
