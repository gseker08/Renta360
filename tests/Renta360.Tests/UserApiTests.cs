using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Renta360.Contracts;

namespace Renta360.Tests;

public class UserApiTests : IClassFixture<ApiFactory>
{
    private const string AdminEmail = "admin@test.local";
    private const string AdminPassword = "Test123!";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly ApiFactory _factory;

    public UserApiTests(ApiFactory factory) => _factory = factory;

    private Task<HttpResponseMessage> TryLoginAsync(string email, string password) =>
        _factory.CreateClient().PostAsJsonAsync("/api/auth/login", new LoginRequest(email, password), Json);

    private HttpClient ClientFor(LoginResponse login)
    {
        var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login.Token);
        return client;
    }

    private async Task<HttpClient> LoginAsync(string email = AdminEmail, string password = AdminPassword)
    {
        var res = await TryLoginAsync(email, password);
        res.EnsureSuccessStatusCode();
        return ClientFor((await res.Content.ReadFromJsonAsync<LoginResponse>(Json))!);
    }

    private static async Task<UserListItemDto> CreateAsync(HttpClient admin, string email, UserRole role = UserRole.Field)
    {
        var res = await admin.PostAsJsonAsync("/api/users", new CreateUserRequest("Test Kullanıcı", email, role, "Sifre123"), Json);
        Assert.Equal(HttpStatusCode.Created, res.StatusCode);
        return (await res.Content.ReadFromJsonAsync<UserListItemDto>(Json))!;
    }

    [Fact]
    public async Task Admin_creates_user_who_can_login_but_cannot_manage_users()
    {
        var admin = await LoginAsync();
        await CreateAsync(admin, "Yeni@Test.local", UserRole.Office);

        var office = await LoginAsync("yeni@test.local", "Sifre123");
        Assert.Equal(HttpStatusCode.OK, (await office.GetAsync("/api/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await office.GetAsync("/api/users")).StatusCode);

        var list = await admin.GetFromJsonAsync<List<UserListItemDto>>("/api/users", Json);
        Assert.Contains(list!, u => u.Email == "yeni@test.local" && u.Role == UserRole.Office);
    }

    [Fact]
    public async Task Duplicate_email_and_short_password_are_rejected()
    {
        var admin = await LoginAsync();
        var res = await admin.PostAsJsonAsync("/api/users", new CreateUserRequest("X", "ADMIN@test.local", UserRole.Field, "kisa"), Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        Assert.Equal(2, (await res.Content.ReadFromJsonAsync<ApiError>(Json))!.Errors.Count);
    }

    [Fact]
    public async Task Deactivating_a_user_ends_the_open_session_immediately()
    {
        var admin = await LoginAsync();
        var user = await CreateAsync(admin, "pasif@test.local");
        var session = await LoginAsync(user.Email, "Sifre123");

        var res = await admin.PutAsJsonAsync($"/api/users/{user.Id}", new UpdateUserRequest(user.FullName, user.Email, user.Role, false), Json);
        res.EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await TryLoginAsync(user.Email, "Sifre123")).StatusCode);
    }

    [Fact]
    public async Task Renaming_a_user_keeps_the_session_but_role_change_ends_it()
    {
        var admin = await LoginAsync();
        var user = await CreateAsync(admin, "rol@test.local");
        var session = await LoginAsync(user.Email, "Sifre123");

        (await admin.PutAsJsonAsync($"/api/users/{user.Id}", new UpdateUserRequest("Yeni Ad", user.Email, user.Role, true), Json)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.OK, (await session.GetAsync("/api/auth/me")).StatusCode);

        (await admin.PutAsJsonAsync($"/api/users/{user.Id}", new UpdateUserRequest("Yeni Ad", user.Email, UserRole.Office, true), Json)).EnsureSuccessStatusCode();
        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/auth/me")).StatusCode);
    }

    [Fact]
    public async Task Admin_cannot_remove_own_admin_access()
    {
        var admin = await LoginAsync();
        var me = (await admin.GetFromJsonAsync<UserDto>("/api/auth/me", Json))!;
        foreach (var request in new[]
        {
            new UpdateUserRequest(me.FullName, me.Email, UserRole.Office, true),
            new UpdateUserRequest(me.FullName, me.Email, UserRole.Admin, false),
        })
            Assert.Equal(HttpStatusCode.BadRequest, (await admin.PutAsJsonAsync($"/api/users/{me.Id}", request, Json)).StatusCode);
    }

    [Fact]
    public async Task Password_reset_and_change_replace_the_old_password_and_sessions()
    {
        var admin = await LoginAsync();
        var user = await CreateAsync(admin, "sifre@test.local");
        var oldSession = await LoginAsync(user.Email, "Sifre123");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.PostAsJsonAsync($"/api/users/{user.Id}/reset-password", new ResetPasswordRequest("Gecici123"), Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await oldSession.GetAsync("/api/auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await TryLoginAsync(user.Email, "Sifre123")).StatusCode);

        var session = await LoginAsync(user.Email, "Gecici123");
        Assert.Equal(HttpStatusCode.BadRequest, (await session.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("yanlis", "Kalici123"), Json)).StatusCode);
        var changed = await session.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest("Gecici123", "Kalici123"), Json);
        changed.EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.Unauthorized, (await session.GetAsync("/api/auth/me")).StatusCode);
        var renewed = ClientFor((await changed.Content.ReadFromJsonAsync<LoginResponse>(Json))!);
        Assert.Equal(HttpStatusCode.OK, (await renewed.GetAsync("/api/auth/me")).StatusCode);
    }
}
