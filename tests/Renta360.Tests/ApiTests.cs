using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Renta360.Contracts;

namespace Renta360.Tests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public string Dir { get; } = Path.Combine(Path.GetTempPath(), "r360-api-" + Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(Dir);
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Sqlite", $"Data Source={Path.Combine(Dir, "test.db")}");
        builder.UseSetting("Storage:Root", Path.Combine(Dir, "storage"));
        builder.UseSetting("SeedSampleData", "true");
        builder.UseSetting("InitialAdmin:Email", "admin@test.local");
        builder.UseSetting("InitialAdmin:Password", "Test123!");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(Dir, true); } catch { /* temizlik en iyi çaba */ }
    }
}

public class ApiTests : IClassFixture<ApiFactory>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };
    private readonly ApiFactory _factory;

    public ApiTests(ApiFactory factory) => _factory = factory;

    private async Task<HttpClient> LoginAsync()
    {
        var client = _factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@test.local", "Test123!"), Json);
        res.EnsureSuccessStatusCode();
        var login = await res.Content.ReadFromJsonAsync<LoginResponse>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", login!.Token);
        return client;
    }

    [Fact]
    public async Task Wrong_password_is_rejected_and_endpoints_require_token()
    {
        var client = _factory.CreateClient();
        var res = await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@test.local", "yanlis"), Json);
        Assert.Equal(HttpStatusCode.Unauthorized, res.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/dashboard")).StatusCode);
    }

    [Fact]
    public async Task Full_rental_flow_from_reservation_to_contract_pdf()
    {
        var client = await LoginAsync();

        var customer = await (await client.PostAsJsonAsync("/api/customers", new CustomerUpsertRequest
        {
            FirstName = "Deniz", LastName = "Kara", IdentityNumber = "11122233344", Phone = "0555 000 00 00",
        }, Json)).Content.ReadFromJsonAsync<CustomerDto>(Json);
        var vehicle = await (await client.PostAsJsonAsync("/api/vehicles", new VehicleUpsertRequest
        {
            Plate = "34 api 99", Brand = "Fiat", Model = "Egea", Color = "Kırmızı", Category = VehicleCategory.Suv, DailyRate = 1000, Mileage = 5000,
        }, Json)).Content.ReadFromJsonAsync<VehicleDto>(Json);
        Assert.Equal("34 API 99", vehicle!.Plate);

        var start = DateTime.Today.AddDays(30).AddHours(10);
        var available = await client.GetFromJsonAsync<List<VehicleDto>>($"/api/rentals/available-vehicles?start={start:s}&end={start.AddDays(2):s}", Json);
        Assert.Contains(available!, v => v.Id == vehicle.Id);

        var createRes = await client.PostAsJsonAsync("/api/rentals", new CreateRentalRequest
        {
            CustomerId = customer!.Id, VehicleId = vehicle.Id, StartDate = start, EndDate = start.AddDays(2), Deposit = 2000,
        }, Json);
        Assert.Equal(HttpStatusCode.Created, createRes.StatusCode);
        var rental = await createRes.Content.ReadFromJsonAsync<RentalDetailDto>(Json);
        var id = rental!.Summary.Id;
        Assert.Equal(9, rental.MissingPickupAngles.Count);
        // Liste ve detay ekranları aracı sınıfına ve rengine göre çizer.
        Assert.Equal(VehicleCategory.Suv, rental.Summary.VehicleCategory);
        Assert.Equal("Kırmızı", rental.Summary.VehicleColor);

        var early = await client.PostAsJsonAsync($"/api/rentals/{id}/deliver", new DeliverRequest(5000, FuelLevel.Full, true, DocumentsChecked: true), Json);
        Assert.Equal(HttpStatusCode.BadRequest, early.StatusCode);

        foreach (var angle in Enum.GetValues<PhotoAngle>())
            (await UploadPhoto(client, id, InspectionStage.Pickup, angle)).EnsureSuccessStatusCode();
        foreach (var type in Enum.GetValues<DocumentType>())
            (await client.PostAsync($"/api/rentals/{id}/documents", new MultipartFormDataContent { { new StringContent(type.ToString()), "type" }, { Image(), "file", "d.jpg" } })).EnsureSuccessStatusCode();
        var png = new ByteArrayContent(TestImages.Png);
        png.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        var sig = new MultipartFormDataContent { { png, "file", "sig.png" } };
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsync($"/api/rentals/{id}/signature", sig)).StatusCode);

        var delivered = await (await client.PostAsJsonAsync($"/api/rentals/{id}/deliver", new DeliverRequest(5000, FuelLevel.Full, true, DocumentsChecked: true), Json))
            .Content.ReadFromJsonAsync<RentalDetailDto>(Json);
        Assert.Equal(RentalStatus.Active, delivered!.Summary.Status);
        Assert.True(delivered.HasSignature);
        Assert.Equal("Yönetici", delivered.DocumentsCheckedBy);
        var signedContract = await client.GetByteArrayAsync($"/api/rentals/{id}/contract.pdf");
        Assert.True(signedContract.Length > 1000);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync($"/api/rentals/{id}/return.pdf")).StatusCode);

        // İmzalı fotoğraf bağlantısı token olmadan açılır, imza bozulunca açılmaz.
        var anon = _factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await anon.GetAsync(delivered.Photos[0].Url)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anon.GetAsync(delivered.Photos[0].Url + "0")).StatusCode);

        foreach (var angle in Enum.GetValues<PhotoAngle>())
            (await UploadPhoto(client, id, InspectionStage.Return, angle)).EnsureSuccessStatusCode();
        var damage = await client.PostAsJsonAsync($"/api/rentals/{id}/damages",
            new AddDamageRequest(InspectionStage.Return, PhotoAngle.Left, "Sol kapı göçük", DamageSeverity.Moderate, null), Json);
        damage.EnsureSuccessStatusCode();

        var comparison = await client.GetFromJsonAsync<List<ComparisonItemDto>>($"/api/rentals/{id}/comparison", Json);
        var left = comparison!.Single(c => c.Angle == PhotoAngle.Left);
        Assert.NotNull(left.PickupPhoto);
        Assert.NotNull(left.ReturnPhoto);
        Assert.Single(left.Damages);

        var returned = await (await client.PostAsJsonAsync($"/api/rentals/{id}/return",
            new ReturnRequest(start.AddDays(2), 5400, FuelLevel.Half, 500, "yakıt", true), Json)).Content.ReadFromJsonAsync<RentalDetailDto>(Json);
        Assert.Equal(RentalStatus.Completed, returned!.Summary.Status);
        Assert.Equal(2500, returned.Summary.TotalAmount);

        var pay = await client.PostAsJsonAsync($"/api/rentals/{id}/payments", new AddPaymentRequest(2500, PaymentMethod.CreditCard, PaymentType.Rental, null), Json);
        pay.EnsureSuccessStatusCode();

        // İmzalı sözleşme teslimde donar: iade, ödeme ve ayar değişikliği belgeyi değiştirmez.
        Assert.Equal(signedContract, await client.GetByteArrayAsync($"/api/rentals/{id}/contract.pdf"));
        var report = await client.GetAsync($"/api/rentals/{id}/return.pdf");
        Assert.Equal("application/pdf", report.Content.Headers.ContentType!.MediaType);
        Assert.True((await report.Content.ReadAsByteArrayAsync()).Length > 1000);
        Assert.Equal(ChargeType.Other, Assert.Single(returned.Charges).Type);

        var detail = await client.GetFromJsonAsync<CustomerDetailDto>($"/api/customers/{customer.Id}", Json);
        Assert.Equal(2500, detail!.TotalPaid);
        Assert.Equal(1, detail.Risk.Damages);
    }

    [Fact]
    public async Task Refresh_token_works_once_and_ends_with_logout()
    {
        var client = _factory.CreateClient();
        async Task<LoginResponse> Read(HttpResponseMessage r) => (await r.Content.ReadFromJsonAsync<LoginResponse>(Json))!;
        Task<HttpResponseMessage> Refresh(string? token) => client.PostAsJsonAsync("/api/auth/refresh", new RefreshRequest(token!), Json);

        var login = await Read(await client.PostAsJsonAsync("/api/auth/login", new LoginRequest("admin@test.local", "Test123!"), Json));
        var refreshed = await Read(await Refresh(login.RefreshToken));
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", refreshed.Token);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/me")).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(login.RefreshToken)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh("uydurma")).StatusCode);
        await client.PostAsJsonAsync("/api/auth/logout", new RefreshRequest(refreshed.RefreshToken!), Json);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Refresh(refreshed.RefreshToken)).StatusCode);
    }

    [Fact]
    public async Task Company_settings_are_saved_and_validated()
    {
        var client = await LoginAsync();
        var settings = (await client.GetFromJsonAsync<CompanySettingsDto>("/api/settings/company", Json))!;
        Assert.NotEmpty(settings.Terms);

        settings.Name = "Kadıköy Oto";
        settings.Terms = new() { "Birinci\nmadde", " ", "İkinci madde" };
        settings.AlertDays = 45;
        (await client.PutAsJsonAsync("/api/settings/company", settings, Json)).EnsureSuccessStatusCode();
        var saved = (await client.GetFromJsonAsync<CompanySettingsDto>("/api/settings/company", Json))!;
        Assert.Equal("Kadıköy Oto", saved.Name);
        Assert.Equal(new[] { "Birinci madde", "İkinci madde" }, saved.Terms);
        Assert.Equal(45, saved.AlertDays);

        settings.Name = "";
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PutAsJsonAsync("/api/settings/company", settings, Json)).StatusCode);
    }

    [Fact]
    public async Task Duplicate_plate_and_invalid_customer_return_turkish_errors()
    {
        var client = await LoginAsync();
        var res = await client.PostAsJsonAsync("/api/vehicles", new VehicleUpsertRequest { Plate = "34 ABC 123", Brand = "x", Model = "y" }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, res.StatusCode);
        var err = await res.Content.ReadFromJsonAsync<ApiError>(Json);
        Assert.Contains("Bu plaka zaten kayıtlı.", err!.Errors);

        var bad = await client.PostAsJsonAsync("/api/customers", new CustomerUpsertRequest { FirstName = "A", LastName = "B", Phone = "1", IdentityNumber = "123" }, Json);
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
    }

    private static ByteArrayContent Image()
    {
        var c = new ByteArrayContent(TestImages.Jpeg);
        c.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
        return c;
    }

    private static Task<HttpResponseMessage> UploadPhoto(HttpClient client, int id, InspectionStage stage, PhotoAngle angle)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(stage.ToString()), "stage" },
            { new StringContent(angle.ToString()), "angle" },
            { Image(), "file", $"{angle}.jpg" },
        };
        return client.PostAsync($"/api/rentals/{id}/photos", form);
    }
}
