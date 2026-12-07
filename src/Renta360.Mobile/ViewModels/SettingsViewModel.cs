using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

public partial class SettingsViewModel : BaseViewModel
{
    private readonly AuthService _auth;
    private readonly AppSettings _settings;

    public SettingsViewModel(ApiClient api, IDialogService dialogs, AuthService auth, AppSettings settings) : base(api, dialogs)
    {
        _auth = auth;
        _settings = settings;
        ServerUrl = settings.ApiBaseUrl;
    }

    public string UserName => _auth.CurrentUser?.FullName ?? "";
    public string UserEmail => _auth.CurrentUser?.Email ?? "";
    public string UserRole => _auth.CurrentUser?.Role.GetDisplayName() ?? "";
    public string Version => $"Renta360 {AppInfo.Current.VersionString}";

    [ObservableProperty] private string _serverUrl;

    [RelayCommand]
    private async Task SaveServerAsync()
    {
        _settings.ApiBaseUrl = ServerUrl.Trim();
        await Dialogs.AlertAsync("Ayarlar", "Sunucu adresi kaydedildi.");
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (!await Dialogs.ConfirmAsync("Çıkış", "Oturumu kapatmak istiyor musunuz?", "Çıkış yap")) return;
        _auth.Logout();
        await Shell.Current.GoToAsync("//login");
    }
}
