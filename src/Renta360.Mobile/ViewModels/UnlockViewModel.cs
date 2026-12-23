using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>Oturum açıkken uygulama kilidini parmak izi veya yüzle açar.</summary>
public partial class UnlockViewModel : BaseViewModel
{
    private readonly AuthService _auth;
    private readonly BiometricService _biometric;

    public UnlockViewModel(ApiClient api, IDialogService dialogs, AuthService auth, BiometricService biometric) : base(api, dialogs)
    {
        _auth = auth;
        _biometric = biometric;
    }

    public string UserName => _auth.CurrentUser?.FullName ?? "";
    public string Greeting => $"Tekrar hoş geldin, {UserName.Split(' ')[0]}";

    [ObservableProperty] private string? _error;

    [RelayCommand]
    public async Task UnlockAsync()
    {
        Error = await _biometric.UnlockAsync("Kilidi aç");
        if (Error is null) await Shell.Current.GoToAsync("//main/today");
    }

    [RelayCommand]
    private Task UsePasswordAsync() => Shell.Current.GoToAsync("//login");
}
