using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

public partial class SettingsViewModel : BaseViewModel
{
    private readonly AuthService _auth;
    private readonly AppSettings _settings;
    private readonly BiometricService _biometric;
    private bool _changingLock;

    public SettingsViewModel(ApiClient api, IDialogService dialogs, AuthService auth, AppSettings settings, BiometricService biometric) : base(api, dialogs)
    {
        _auth = auth;
        _settings = settings;
        _biometric = biometric;
        _isLockEnabled = biometric.IsEnabled;
        ServerUrl = settings.ApiBaseUrl;
    }

    public string UserName => _auth.CurrentUser?.FullName ?? "";
    public string UserEmail => _auth.CurrentUser?.Email ?? "";
    public string UserRole => _auth.CurrentUser?.Role.GetDisplayName() ?? "";
    public string Version => $"Renta360 {AppInfo.Current.VersionString}";

    public bool IsAdmin => _auth.IsAdmin;

    [ObservableProperty] private string _serverUrl;

    /// <summary>Açılışta parmak izi veya yüz istensin mi?</summary>
    [ObservableProperty] private bool _isLockEnabled;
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

    partial void OnIsLockEnabledChanged(bool value)
    {
        if (!_changingLock) _ = ChangeLockAsync(value);
    }

    private async Task ChangeLockAsync(bool enable)
    {
        // Açarken bir kez doğrulanır; çalışmayan bir kilit açılmaz.
        var error = enable ? await _biometric.UnlockAsync("Kilidi etkinleştir") : null;
        if (error is null)
        {
            _biometric.IsEnabled = enable;
            return;
        }
        _changingLock = true;
        IsLockEnabled = false;
        _changingLock = false;
        await Dialogs.AlertAsync("Parmak izi veya yüz", error);
    }

    [RelayCommand]
    private Task OpenCompanyAsync() => GoToAsync("company");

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
        await Api.LogoutAsync();
        await Shell.Current.GoToAsync("//login");
    }
}
