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

    public bool IsAdmin => _auth.IsAdmin;

    [ObservableProperty] private string _serverUrl;
    [ObservableProperty] private bool _isServerOpen;
    [ObservableProperty] private string _usersText = "Hesaplar ve roller";

    /// <summary>Kullanıcı sayısı yalnızca bilgi amaçlıdır; alınamazsa ayarlar yine açılır.</summary>
    public async Task LoadAsync()
    {
        if (!IsAdmin) return;
        try
        {
            var users = await Api.GetUsersAsync();
            UsersText = UsersViewModel.CountText(users);
        }
        catch (ApiException) { }
    }

    [RelayCommand]
    private void ToggleServer() => IsServerOpen = !IsServerOpen;

    [RelayCommand]
    private Task ChangePasswordAsync() => GoToAsync("changepassword");

    [RelayCommand]
    private Task OpenUsersAsync() => GoToAsync("users");

    [RelayCommand]
    private async Task SaveServerAsync()
    {
        _settings.ApiBaseUrl = ServerUrl.Trim();
        IsServerOpen = false;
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
