using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

public partial class LoginViewModel : BaseViewModel
{
    private readonly AppSettings _settings;

    public LoginViewModel(ApiClient api, IDialogService dialogs, AppSettings settings) : base(api, dialogs)
    {
        _settings = settings;
        ServerUrl = settings.ApiBaseUrl;
    }

    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string _serverUrl;
    [ObservableProperty] private bool _showServer;

    [RelayCommand]
    private void ToggleServer() => ShowServer = !ShowServer;

    [RelayCommand]
    private async Task LoginAsync()
    {
        if (string.IsNullOrWhiteSpace(Email) || string.IsNullOrWhiteSpace(Password))
        {
            await Dialogs.AlertAsync("Giriş", "E-posta ve şifre girin.");
            return;
        }
        if (!string.IsNullOrWhiteSpace(ServerUrl)) _settings.ApiBaseUrl = ServerUrl.Trim();
        var ok = await RunAsync(() => Api.LoginAsync(Email.Trim(), Password));
        if (ok)
        {
            Password = "";
            await Shell.Current.GoToAsync("//main/today");
        }
    }
}
