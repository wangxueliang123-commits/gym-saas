using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Gym.Desktop;

public partial class MainWindowViewModel : ObservableObject
{
    [ObservableProperty] private string _tenantCode = "fitpro";
    [ObservableProperty] private string _userName = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _status = "请登录后办理签到、开卡和收银。当前版本只保留客户端骨架，接口对接在后续迭代完成。";

    [RelayCommand]
    private void Login()
    {
        if (string.IsNullOrWhiteSpace(UserName) || string.IsNullOrWhiteSpace(Password))
        {
            Status = "请输入账号和密码";
            return;
        }

        Status = $"已记录登录请求（{TenantCode} / {UserName}）。";
    }
}
