using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Renta360.Contracts;
using Renta360.Mobile.Controls;
using Renta360.Mobile.Converters;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

/// <summary>Kullanıcı listesi (yalnızca yönetici).</summary>
public partial class UsersViewModel : BaseViewModel
{
    public UsersViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) { }

    public ObservableCollection<UserListItemDto> Active { get; } = new();
    public ObservableCollection<UserListItemDto> Passive { get; } = new();
    public bool HasPassive => Passive.Count > 0;
    public string PassiveText => HasPassive ? $"aktif kullanıcı,\n{Passive.Count} pasif" : "aktif kullanıcı";

    public static string CountText(IReadOnlyCollection<UserListItemDto> users)
    {
        var active = users.Count(u => u.IsActive);
        return active == users.Count ? $"{active} aktif" : $"{active} aktif, {users.Count - active} pasif";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        await RunAsync(async () =>
        {
            var users = await Api.GetUsersAsync();
            Active.Clear();
            Passive.Clear();
            foreach (var u in users) (u.IsActive ? Active : Passive).Add(u);
            OnPropertyChanged(nameof(HasPassive));
            OnPropertyChanged(nameof(PassiveText));
        });
    }

    [RelayCommand]
    private Task OpenAsync(UserListItemDto user) => GoToAsync("useredit", new Dictionary<string, object> { ["id"] = user.Id });

    [RelayCommand]
    private Task AddAsync() => GoToAsync("useredit");
}

/// <summary>Kullanıcı ekleme ve düzenleme.</summary>
public partial class UserEditViewModel : BaseViewModel, IQueryAttributable
{
    public const int MinPasswordLength = 8;
    private int _id;

    public UserEditViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs)
    {
        Title = "Yeni kullanıcı";
        Roles = new[] { UserRole.Admin, UserRole.Office, UserRole.Field }.Select(r => new RoleOption(r)).ToList();
        ApplyRole();
    }

    public IReadOnlyList<RoleOption> Roles { get; }
    public IReadOnlyList<PermissionLine> Permissions { get; private set; } = Array.Empty<PermissionLine>();

    [ObservableProperty] private string _fullName = "";
    [ObservableProperty] private string _email = "";
    [ObservableProperty] private string _password = "";
    [ObservableProperty] private string? _subtitle;
    [ObservableProperty] private bool _isActive = true;
    [ObservableProperty] private UserRole _role = UserRole.Field;
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsNew))] private bool _isExisting;
    public bool IsNew => !IsExisting;

    partial void OnRoleChanged(UserRole value) => ApplyRole();

    public void ApplyQueryAttributes(IDictionary<string, object> query)
    {
        _id = ReadId(query);
        if (_id == 0) return;
        IsExisting = true;
        Title = "Kullanıcıyı düzenle";
        _ = RunAsync(async () =>
        {
            var u = await Api.GetUserAsync(_id);
            FullName = u.FullName;
            Subtitle = u.FullName;
            Email = u.Email;
            Role = u.Role;
            IsActive = u.IsActive;
        });
    }

    [RelayCommand]
    private void SelectRole(RoleOption option) => Role = option.Role;

    private void ApplyRole()
    {
        foreach (var r in Roles) r.IsSelected = r.Role == Role;
        Permissions = new[]
        {
            new PermissionLine("Teslim, iade, fotoğraf, tahsilat", true),
            new PermissionLine("Kiralama, araç ve müşteri kaydı", Role is UserRole.Admin or UserRole.Office),
            new PermissionLine("Kullanıcı yönetimi", Role == UserRole.Admin),
        };
        OnPropertyChanged(nameof(Permissions));
    }

    [RelayCommand]
    private async Task ResetPasswordAsync()
    {
        var password = await Shell.Current.CurrentPage.DisplayPromptAsync("Şifreyi sıfırla",
            $"Yeni şifre (en az {MinPasswordLength} karakter). Kullanıcının açık oturumları kapanır.", "Sıfırla", "Vazgeç");
        if (password is null) return;
        if (password.Length < MinPasswordLength)
        {
            await Dialogs.AlertAsync("Şifre", $"Şifre en az {MinPasswordLength} karakter olmalıdır.");
            return;
        }
        if (await RunAsync(() => Api.ResetUserPasswordAsync(_id, password)))
            await Dialogs.AlertAsync("Şifre sıfırlandı", "Yeni şifreyi kullanıcıya iletin.");
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (string.IsNullOrWhiteSpace(FullName) || string.IsNullOrWhiteSpace(Email))
        {
            await Dialogs.AlertAsync("Kullanıcı", "Ad soyad ve e-posta zorunludur.");
            return;
        }
        if (IsNew && Password.Length < MinPasswordLength)
        {
            await Dialogs.AlertAsync("Şifre", $"Şifre en az {MinPasswordLength} karakter olmalıdır.");
            return;
        }
        var ok = await RunAsync(async () =>
        {
            if (IsNew) await Api.CreateUserAsync(new CreateUserRequest(FullName.Trim(), Email.Trim(), Role, Password));
            else await Api.UpdateUserAsync(_id, new UpdateUserRequest(FullName.Trim(), Email.Trim(), Role, IsActive));
        });
        if (ok) await Shell.Current.GoToAsync("..");
    }
}

public partial class RoleOption : ObservableObject
{
    public RoleOption(UserRole role) => Role = role;
    public UserRole Role { get; }
    public string Name => RoleShortConverter.Name(Role);

    [ObservableProperty, NotifyPropertyChangedFor(nameof(Background), nameof(TextColor))] private bool _isSelected;
    public Color Background => IsSelected ? Palette.Blue : Colors.Transparent;
    public Color TextColor => IsSelected ? Colors.White : Palette.Ink;
}

public record PermissionLine(string Text, bool Allowed)
{
    public bool Denied => !Allowed;
    public string State => Allowed ? "Yapabilir" : "Yapamaz";
    public Color TextColor => Allowed ? Palette.Ink : Palette.Muted;
}

/// <summary>Kullanıcının kendi şifresini değiştirmesi.</summary>
public partial class ChangePasswordViewModel : BaseViewModel
{
    public ChangePasswordViewModel(ApiClient api, IDialogService dialogs) : base(api, dialogs) { }

    [ObservableProperty] private string _current = "";
    [ObservableProperty] private string _new = "";
    [ObservableProperty] private string _repeat = "";

    [RelayCommand]
    private async Task SaveAsync()
    {
        var error = Current.Length == 0 ? "Mevcut şifrenizi girin."
            : New.Length < UserEditViewModel.MinPasswordLength ? $"Yeni şifre en az {UserEditViewModel.MinPasswordLength} karakter olmalıdır."
            : New != Repeat ? "Yeni şifreler birbiriyle aynı değil." : null;
        if (error is not null)
        {
            await Dialogs.AlertAsync("Şifre", error);
            return;
        }
        if (!await RunAsync(() => Api.ChangePasswordAsync(Current, New))) return;
        await Dialogs.AlertAsync("Şifre değişti", "Diğer cihazlardaki oturumlarınız kapatıldı.");
        await Shell.Current.GoToAsync("..");
    }
}
