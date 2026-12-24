using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Renta360.Contracts;

namespace Renta360.Mobile.Services;

/// <summary>Renta360 Web API istemcisi.</summary>
public class ApiClient
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private readonly HttpClient _http;
    private readonly AppSettings _settings;
    private readonly AuthService _auth;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    /// <summary>Oturum süresi dolduğunda (401) tetiklenir.</summary>
    public event EventHandler? Unauthorized;

    public ApiClient(HttpClient http, AppSettings settings, AuthService auth)
    {
        _http = http;
        _http.Timeout = TimeSpan.FromSeconds(60);
        _settings = settings;
        _auth = auth;
    }

    public string AbsoluteUrl(string relative) => _settings.AbsoluteUrl(relative);

    // ---- Kimlik ----
    public async Task<LoginResponse> LoginAsync(string email, string password)
    {
        var login = await SendAsync<LoginResponse>(HttpMethod.Post, "/api/auth/login", new LoginRequest(email, password), authorize: false);
        await _auth.SaveAsync(login);
        return login;
    }

    /// <summary>Oturumu kapatır. Sunucuya ulaşılamasa da bu cihazdaki oturum biter.</summary>
    public async Task LogoutAsync()
    {
        var refresh = _auth.RefreshToken;
        _auth.Logout();
        if (refresh is null) return;
        try { await SendAsync<object?>(HttpMethod.Post, "/api/auth/logout", new RefreshRequest(refresh), authorize: false); }
        catch (ApiException) { /* sunucudaki anahtar süresi dolunca silinir */ }
    }

    /// <summary>Şifreyi değiştirir. Diğer cihazlardaki oturumlar kapanır, bu cihaz yeni token ile devam eder.</summary>
    public async Task ChangePasswordAsync(string currentPassword, string newPassword) =>
        await _auth.SaveAsync(await SendAsync<LoginResponse>(HttpMethod.Post, "/api/auth/change-password", new ChangePasswordRequest(currentPassword, newPassword)));

    // ---- Kullanıcılar (yalnızca yönetici) ----
    public Task<List<UserListItemDto>> GetUsersAsync() => SendAsync<List<UserListItemDto>>(HttpMethod.Get, "/api/users");
    public Task<UserListItemDto> GetUserAsync(int id) => SendAsync<UserListItemDto>(HttpMethod.Get, $"/api/users/{id}");
    public Task<UserListItemDto> CreateUserAsync(CreateUserRequest r) => SendAsync<UserListItemDto>(HttpMethod.Post, "/api/users", r);
    public Task<UserListItemDto> UpdateUserAsync(int id, UpdateUserRequest r) => SendAsync<UserListItemDto>(HttpMethod.Put, $"/api/users/{id}", r);
    public Task ResetUserPasswordAsync(int id, string newPassword) =>
        SendAsync<object?>(HttpMethod.Post, $"/api/users/{id}/reset-password", new ResetPasswordRequest(newPassword));

    // ---- Pano ----
    public Task<DashboardDto> GetDashboardAsync() => SendAsync<DashboardDto>(HttpMethod.Get, "/api/dashboard");

    // ---- Araçlar ----
    public Task<List<VehicleDto>> GetVehiclesAsync(string? q = null, VehicleStatus? status = null) =>
        SendAsync<List<VehicleDto>>(HttpMethod.Get, "/api/vehicles" + Query(("q", q), ("status", status?.ToString())));
    public Task<VehicleDetailDto> GetVehicleAsync(int id) => SendAsync<VehicleDetailDto>(HttpMethod.Get, $"/api/vehicles/{id}");
    public Task<VehicleDto> CreateVehicleAsync(VehicleUpsertRequest r) => SendAsync<VehicleDto>(HttpMethod.Post, "/api/vehicles", r);
    public Task<VehicleDto> UpdateVehicleAsync(int id, VehicleUpsertRequest r) => SendAsync<VehicleDto>(HttpMethod.Put, $"/api/vehicles/{id}", r);
    public Task<MaintenanceDto> AddMaintenanceAsync(int id, AddMaintenanceRequest r) => SendAsync<MaintenanceDto>(HttpMethod.Post, $"/api/vehicles/{id}/maintenance", r);

    public Task MarkDamageRepairedAsync(int id, int damageId) => SendAsync<object?>(HttpMethod.Post, $"/api/vehicles/{id}/damages/{damageId}/repaired");

    // ---- Müşteriler ----
    public Task<List<CustomerDto>> GetCustomersAsync(string? q = null, bool blacklisted = false) =>
        SendAsync<List<CustomerDto>>(HttpMethod.Get, "/api/customers" + Query(("q", q), ("blacklisted", blacklisted ? "true" : null)));
    public Task<CustomerDetailDto> GetCustomerAsync(int id) => SendAsync<CustomerDetailDto>(HttpMethod.Get, $"/api/customers/{id}");
    public Task<CustomerDto> CreateCustomerAsync(CustomerUpsertRequest r) => SendAsync<CustomerDto>(HttpMethod.Post, "/api/customers", r);
    public Task<CustomerDto> UpdateCustomerAsync(int id, CustomerUpsertRequest r) => SendAsync<CustomerDto>(HttpMethod.Put, $"/api/customers/{id}", r);

    // ---- Kiralamalar ----
    public Task<List<RentalSummaryDto>> GetRentalsAsync(string? q = null, RentalStatus? status = null, bool overdue = false) =>
        SendAsync<List<RentalSummaryDto>>(HttpMethod.Get, "/api/rentals" + Query(("q", q), ("status", status?.ToString()), ("overdue", overdue ? "true" : null)));
    public Task<RentalDetailDto> GetRentalAsync(int id) => SendAsync<RentalDetailDto>(HttpMethod.Get, $"/api/rentals/{id}");
    public Task<List<VehicleDto>> GetAvailableVehiclesAsync(DateTime start, DateTime end, int? excludeRentalId = null) =>
        SendAsync<List<VehicleDto>>(HttpMethod.Get, "/api/rentals/available-vehicles" + Query(("start", Iso(start)), ("end", Iso(end)), ("excludeRentalId", excludeRentalId?.ToString())));
    public Task<PriceQuoteDto> GetQuoteAsync(int vehicleId, DateTime start, DateTime end, decimal? dailyRate, decimal discount) =>
        SendAsync<PriceQuoteDto>(HttpMethod.Get, "/api/rentals/quote" + Query(("vehicleId", vehicleId.ToString()), ("start", Iso(start)), ("end", Iso(end)),
            ("dailyRate", dailyRate?.ToString(CultureInfo.InvariantCulture)), ("discount", discount.ToString(CultureInfo.InvariantCulture))));
    public Task<RentalDetailDto> CreateRentalAsync(CreateRentalRequest r) => SendAsync<RentalDetailDto>(HttpMethod.Post, "/api/rentals", r);
    public Task<RentalDetailDto> DeliverAsync(int id, DeliverRequest r) => SendAsync<RentalDetailDto>(HttpMethod.Post, $"/api/rentals/{id}/deliver", r);
    public Task<RentalDetailDto> ReturnAsync(int id, ReturnRequest r) => SendAsync<RentalDetailDto>(HttpMethod.Post, $"/api/rentals/{id}/return", r);
    public Task<RentalDetailDto> CancelAsync(int id) => SendAsync<RentalDetailDto>(HttpMethod.Post, $"/api/rentals/{id}/cancel");
    public Task<PaymentDto> AddPaymentAsync(int id, AddPaymentRequest r) => SendAsync<PaymentDto>(HttpMethod.Post, $"/api/rentals/{id}/payments", r);
    public Task<DamageDto> AddDamageAsync(int id, AddDamageRequest r) => SendAsync<DamageDto>(HttpMethod.Post, $"/api/rentals/{id}/damages", r);
    public Task DeleteDamageAsync(int id, int damageId) => SendAsync<object?>(HttpMethod.Delete, $"/api/rentals/{id}/damages/{damageId}");
    public Task<RentalDetailDto> UpdateRentalAsync(int id, UpdateRentalRequest r) => SendAsync<RentalDetailDto>(HttpMethod.Put, $"/api/rentals/{id}", r);
    public Task<ExtensionQuoteDto> GetExtensionQuoteAsync(int id, DateTime newEnd) =>
        SendAsync<ExtensionQuoteDto>(HttpMethod.Get, $"/api/rentals/{id}/extension-quote" + Query(("newEndDate", Iso(newEnd))));
    public Task<RentalDetailDto> ExtendAsync(int id, DateTime newEnd) =>
        SendAsync<RentalDetailDto>(HttpMethod.Post, $"/api/rentals/{id}/extend", new ExtendRentalRequest(newEnd));
    public Task<ReturnQuoteDto> GetReturnQuoteAsync(int id, DateTime returnDate, decimal extraCharges) =>
        SendAsync<ReturnQuoteDto>(HttpMethod.Get, $"/api/rentals/{id}/return-quote" +
            Query(("returnDate", Iso(returnDate)), ("extraCharges", extraCharges.ToString(CultureInfo.InvariantCulture))));
    public Task<RentalDetailDto> VoidPaymentAsync(int id, int paymentId, string reason) =>
        SendAsync<RentalDetailDto>(HttpMethod.Post, $"/api/rentals/{id}/payments/{paymentId}/void", new VoidPaymentRequest(reason));
    public Task MarkKabisAsync(int id, InspectionStage stage) => SendAsync<object?>(HttpMethod.Post, $"/api/rentals/{id}/kabis?stage={stage}");

    // ---- İşletme ayarları ----
    public Task<CompanySettingsDto> GetCompanySettingsAsync() => SendAsync<CompanySettingsDto>(HttpMethod.Get, "/api/settings/company");
    public Task<CompanySettingsDto> SaveCompanySettingsAsync(CompanySettingsDto s) => SendAsync<CompanySettingsDto>(HttpMethod.Put, "/api/settings/company", s);

    public Task MarkNoDifferenceAsync(int id, PhotoAngle angle) =>
        SendAsync<object?>(HttpMethod.Post, $"/api/rentals/{id}/comparison/{angle}/no-difference");
    public Task<List<ComparisonItemDto>> GetComparisonAsync(int id) => SendAsync<List<ComparisonItemDto>>(HttpMethod.Get, $"/api/rentals/{id}/comparison");

    public async Task<PhotoDto> UploadPhotoAsync(int rentalId, InspectionStage stage, PhotoAngle angle, Stream photo, string contentType,
        DateTime takenAt, Location? location)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(stage.ToString()), "stage" },
            { new StringContent(angle.ToString()), "angle" },
            { new StringContent(takenAt.ToString("s", CultureInfo.InvariantCulture)), "takenAt" },
        };
        if (location is not null)
        {
            form.Add(new StringContent(location.Latitude.ToString(CultureInfo.InvariantCulture)), "latitude");
            form.Add(new StringContent(location.Longitude.ToString(CultureInfo.InvariantCulture)), "longitude");
        }
        var file = new StreamContent(photo);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        form.Add(file, "file", $"{angle}.jpg");
        return await SendAsync<PhotoDto>(HttpMethod.Post, $"/api/rentals/{rentalId}/photos", form);
    }

    public async Task<RentalDocumentDto> UploadDocumentAsync(int rentalId, DocumentType type, Stream photo, string contentType, DateTime takenAt)
    {
        var file = new StreamContent(photo);
        file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
        var form = new MultipartFormDataContent
        {
            { new StringContent(type.ToString()), "type" },
            { new StringContent(takenAt.ToString("s", CultureInfo.InvariantCulture)), "takenAt" },
            { file, "file", $"{type}.jpg" },
        };
        return await SendAsync<RentalDocumentDto>(HttpMethod.Post, $"/api/rentals/{rentalId}/documents", form);
    }

    public async Task UploadSignatureAsync(int rentalId, Stream png)
    {
        var file = new StreamContent(png);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var form = new MultipartFormDataContent { { file, "file", "signature.png" } };
        await SendAsync<object?>(HttpMethod.Post, $"/api/rentals/{rentalId}/signature", form);
    }

    /// <summary>Sözleşme PDF'ini önbelleğe indirir ve dosya yolunu döner.</summary>
    public Task<string> DownloadContractAsync(int rentalId, string contractNumber) =>
        DownloadAsync($"/api/rentals/{rentalId}/contract.pdf", $"{contractNumber}.pdf");

    /// <summary>İade belgesini önbelleğe indirir ve dosya yolunu döner.</summary>
    public Task<string> DownloadReturnReportAsync(int rentalId, string contractNumber) =>
        DownloadAsync($"/api/rentals/{rentalId}/return.pdf", $"{contractNumber}-iade.pdf");

    private async Task<string> DownloadAsync(string url, string fileName)
    {
        using var res = await SendRawAsync(HttpMethod.Get, url, null, authorize: true);
        var path = Path.Combine(FileSystem.CacheDirectory, fileName);
        await using var fs = File.Create(path);
        await res.Content.CopyToAsync(fs);
        return path;
    }

    // ---- Altyapı ----

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body = null, bool authorize = true)
    {
        using var res = await SendRawAsync(method, path, body, authorize);
        if (res.StatusCode == HttpStatusCode.NoContent || typeof(T) == typeof(object)) return default!;
        return (await res.Content.ReadFromJsonAsync<T>(JsonOptions))!;
    }

    /// <summary>İsteği gönderir; oturum bitmişse önce yeniler. Hata yanıtını <see cref="ApiException"/> olarak fırlatır.</summary>
    private async Task<HttpResponseMessage> SendRawAsync(HttpMethod method, string path, object? body, bool authorize)
    {
        if (authorize && _auth.NeedsRefresh) await RefreshAsync(_auth.Token);
        var token = _auth.Token;
        var res = await SendOnceAsync(method, path, body, authorize);
        // Cihaz saati yanlışsa token beklenmedik anda bitebilir: yenileyip bir kez daha dene.
        // Fotoğraf gibi akış gövdeleri okunduğu için yeniden gönderilemez.
        if (res.StatusCode == HttpStatusCode.Unauthorized && authorize && _auth.RefreshToken is not null && body is not HttpContent)
        {
            res.Dispose();
            await RefreshAsync(token);
            res = await SendOnceAsync(method, path, body, authorize);
        }
        try
        {
            await EnsureSuccessAsync(res);
            return res;
        }
        catch
        {
            res.Dispose();
            throw;
        }
    }

    /// <param name="usedToken">İsteğin kullandığı token. Bu sırada başka istek yenilediyse tekrar yenilenmez.</param>
    private async Task RefreshAsync(string? usedToken)
    {
        await _refreshLock.WaitAsync();
        try
        {
            if (_auth.Token != usedToken || _auth.RefreshToken is not { } refresh) return;
            using var res = await SendOnceAsync(HttpMethod.Post, "/api/auth/refresh", new RefreshRequest(refresh), authorize: false);
            await EnsureSuccessAsync(res);
            await _auth.SaveAsync((await res.Content.ReadFromJsonAsync<LoginResponse>(JsonOptions))!);
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    private async Task<HttpResponseMessage> SendOnceAsync(HttpMethod method, string path, object? body, bool authorize)
    {
        using var req = Build(method, path, body, authorize);
        try
        {
            return await _http.SendAsync(req);
        }
        catch (HttpRequestException)
        {
            throw new ApiException($"Sunucuya ulaşılamadı ({_settings.ApiBaseUrl}). İnternet bağlantınızı ve Ayarlar'daki sunucu adresini kontrol edin.");
        }
        catch (TaskCanceledException)
        {
            throw new ApiException("Sunucu zamanında yanıt vermedi. Tekrar deneyin.");
        }
    }

    private HttpRequestMessage Build(HttpMethod method, string path, object? body, bool authorize)
    {
        var req = new HttpRequestMessage(method, _settings.ApiBaseUrl + path);
        if (authorize && _auth.Token is not null)
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _auth.Token);
        if (body is HttpContent content) req.Content = content;
        else if (body is not null) req.Content = JsonContent.Create(body, body.GetType(), options: JsonOptions);
        return req;
    }

    private async Task EnsureSuccessAsync(HttpResponseMessage res)
    {
        if (res.IsSuccessStatusCode) return;
        if (res.StatusCode == HttpStatusCode.Unauthorized && _auth.Token is not null)
        {
            _auth.Logout();
            Unauthorized?.Invoke(this, EventArgs.Empty);
            throw new ApiException("Oturumunuzun süresi doldu. Lütfen tekrar giriş yapın.", res.StatusCode);
        }
        if (res.StatusCode == HttpStatusCode.Forbidden)
            throw new ApiException("Bu işlem için yetkiniz yok.", res.StatusCode);

        ApiError? error = null;
        try { error = await res.Content.ReadFromJsonAsync<ApiError>(JsonOptions); } catch { /* gövde JSON değil */ }
        throw new ApiException(error?.Message ?? $"İşlem başarısız ({(int)res.StatusCode}).", res.StatusCode, error?.Errors);
    }

    private static string Iso(DateTime d) => d.ToString("s", CultureInfo.InvariantCulture);

    private static string Query(params (string Key, string? Value)[] items)
    {
        var parts = items.Where(i => !string.IsNullOrWhiteSpace(i.Value))
            .Select(i => $"{i.Key}={Uri.EscapeDataString(i.Value!)}").ToList();
        return parts.Count == 0 ? "" : "?" + string.Join("&", parts);
    }
}
