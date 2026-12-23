using System.Text.Json;
using Renta360.Contracts;

namespace Renta360.Mobile.Services;

/// <summary>Oturum: JWT ve yenileme anahtarı SecureStorage'da saklanır.</summary>
public class AuthService
{
    private const string TokenKey = "auth_token";
    private const string UserKey = "auth_user";
    private const string ExpiresKey = "auth_expires";
    private const string RefreshKey = "auth_refresh";
    private const string RefreshExpiresKey = "auth_refresh_expires";

    public string? Token { get; private set; }
    public string? RefreshToken { get; private set; }
    private DateTime _expiresUtc;
    public UserDto? CurrentUser { get; private set; }

    /// <summary>Token bitti ya da birkaç dakika içinde bitecek; istekten önce yenilenmeli.</summary>
    public bool NeedsRefresh => RefreshToken is not null && _expiresUtc <= DateTime.UtcNow.AddMinutes(5);

    public bool IsAdmin => CurrentUser?.Role == UserRole.Admin;
    public bool IsAdminOrOffice => CurrentUser?.Role is UserRole.Admin or UserRole.Office;

    public async Task<bool> RestoreAsync()
    {
        try
        {
            var token = await SecureStorage.Default.GetAsync(TokenKey);
            var user = await SecureStorage.Default.GetAsync(UserKey);
            var expires = ParseUtc(await SecureStorage.Default.GetAsync(ExpiresKey));
            var refresh = await SecureStorage.Default.GetAsync(RefreshKey);
            var refreshExpires = ParseUtc(await SecureStorage.Default.GetAsync(RefreshExpiresKey));
            if (refreshExpires <= DateTime.UtcNow) refresh = null;
            // Token bitmiş olsa da yenileme anahtarı geçerliyse ilk istekte şifre sormadan yenilenir.
            if (token is null || user is null || (expires <= DateTime.UtcNow && refresh is null)) return false;
            Token = token;
            RefreshToken = refresh;
            _expiresUtc = expires;
            CurrentUser = JsonSerializer.Deserialize<UserDto>(user, ApiClient.JsonOptions);
            return CurrentUser is not null;
        }
        catch
        {
            return false;
        }
    }

    private static DateTime ParseUtc(string? value) =>
        DateTime.TryParse(value, null, System.Globalization.DateTimeStyles.RoundtripKind, out var d) ? d.ToUniversalTime() : DateTime.MinValue;

    public async Task SaveAsync(LoginResponse login)
    {
        Token = login.Token;
        RefreshToken = login.RefreshToken;
        _expiresUtc = login.ExpiresAt.ToUniversalTime();
        CurrentUser = login.User;
        await SecureStorage.Default.SetAsync(TokenKey, login.Token);
        await SecureStorage.Default.SetAsync(UserKey, JsonSerializer.Serialize(login.User, ApiClient.JsonOptions));
        await SecureStorage.Default.SetAsync(ExpiresKey, login.ExpiresAt.ToUniversalTime().ToString("o"));
        if (login.RefreshToken is null)
        {
            SecureStorage.Default.Remove(RefreshKey);
            SecureStorage.Default.Remove(RefreshExpiresKey);
            return;
        }
        await SecureStorage.Default.SetAsync(RefreshKey, login.RefreshToken);
        await SecureStorage.Default.SetAsync(RefreshExpiresKey, (login.RefreshExpiresAt ?? DateTime.UtcNow).ToUniversalTime().ToString("o"));
    }

    public void Logout()
    {
        Token = null;
        RefreshToken = null;
        CurrentUser = null;
        SecureStorage.Default.Remove(TokenKey);
        SecureStorage.Default.Remove(UserKey);
        SecureStorage.Default.Remove(ExpiresKey);
        SecureStorage.Default.Remove(RefreshKey);
        SecureStorage.Default.Remove(RefreshExpiresKey);
    }
}
