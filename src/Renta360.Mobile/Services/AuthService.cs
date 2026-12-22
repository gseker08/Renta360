using System.Text.Json;
using Renta360.Contracts;

namespace Renta360.Mobile.Services;

/// <summary>Oturum: JWT token SecureStorage'da saklanır.</summary>
public class AuthService
{
    private const string TokenKey = "auth_token";
    private const string UserKey = "auth_user";
    private const string ExpiresKey = "auth_expires";

    public string? Token { get; private set; }
    public UserDto? CurrentUser { get; private set; }

    public bool IsAdmin => CurrentUser?.Role == UserRole.Admin;
    public bool IsAdminOrOffice => CurrentUser?.Role is UserRole.Admin or UserRole.Office;

    public async Task<bool> RestoreAsync()
    {
        try
        {
            var token = await SecureStorage.Default.GetAsync(TokenKey);
            var user = await SecureStorage.Default.GetAsync(UserKey);
            var expires = await SecureStorage.Default.GetAsync(ExpiresKey);
            if (token is null || user is null || !DateTime.TryParse(expires, null, System.Globalization.DateTimeStyles.RoundtripKind, out var exp) || exp <= DateTime.UtcNow)
                return false;
            Token = token;
            CurrentUser = JsonSerializer.Deserialize<UserDto>(user, ApiClient.JsonOptions);
            return CurrentUser is not null;
        }
        catch
        {
            return false;
        }
    }

    public async Task SaveAsync(LoginResponse login)
    {
        Token = login.Token;
        CurrentUser = login.User;
        await SecureStorage.Default.SetAsync(TokenKey, login.Token);
        await SecureStorage.Default.SetAsync(UserKey, JsonSerializer.Serialize(login.User, ApiClient.JsonOptions));
        await SecureStorage.Default.SetAsync(ExpiresKey, login.ExpiresAt.ToUniversalTime().ToString("o"));
    }

    public void Logout()
    {
        Token = null;
        CurrentUser = null;
        SecureStorage.Default.Remove(TokenKey);
        SecureStorage.Default.Remove(UserKey);
        SecureStorage.Default.Remove(ExpiresKey);
    }
}
