using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;
using Renta360.Core.Services;

namespace Renta360.Tests;

public static class TestImages
{
    /// <summary>Geçerli 1x1 PNG.</summary>
    public static readonly byte[] Png = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8BQDwAEhQGAhKmMIQAAAABJRU5ErkJggg==");

    /// <summary>JPEG imzası taşıyan sahte veri.</summary>
    public static readonly byte[] Jpeg = { 0xFF, 0xD8, 0xFF, 0xE0, 0, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F' };
}

public sealed class FixedTime : TimeProvider
{
    private DateTimeOffset _now;
    public FixedTime(DateTime localNow) => _now = new DateTimeOffset(localNow, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => _now;
    public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    public void Advance(TimeSpan by) => _now = _now.Add(by);
}

/// <summary>Her test için bellek içi SQLite veritabanı ve geçici dosya klasörü.</summary>
public sealed class TestContext : IDisposable
{
    private readonly SqliteConnection _conn;
    public AppDbContext Db { get; }
    public FixedTime Time { get; } = new(new DateTime(2026, 12, 7, 10, 0, 0));
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "r360-tests-" + Guid.NewGuid().ToString("N"));
    public LocalFileStorage Files { get; }
    public RentalService Rentals { get; }
    public InspectionService Inspection { get; }

    public TestContext(bool requireInspection = true)
    {
        _conn = new SqliteConnection("DataSource=:memory:");
        _conn.Open();
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        DatabaseInitializer.Migrate(Db);
        Files = new LocalFileStorage(StorageRoot);
        Rentals = new RentalService(Db, Time, new RentalOptions { RequireInspection = requireInspection });
        Inspection = new InspectionService(Db, Files, Time);
    }

    public Vehicle AddVehicle(string plate = "34 TST 01", decimal rate = 1000, VehicleStatus status = VehicleStatus.Available)
    {
        var v = new Vehicle { Plate = plate, Brand = "Renault", Model = "Clio", DailyRate = rate, Mileage = 10000, Status = status };
        Db.Vehicles.Add(v);
        Db.SaveChanges();
        return v;
    }

    public Customer AddCustomer(bool blacklisted = false)
    {
        var c = new Customer { FirstName = "Test", LastName = "Kişi", IdentityNumber = Random.Shared.NextInt64(10000000000, 99999999999).ToString(), Phone = "0500", IsBlacklisted = blacklisted };
        Db.Customers.Add(c);
        Db.SaveChanges();
        return c;
    }

    public async Task<Rental> ReserveAsync(Vehicle v, Customer c, DateTime start, DateTime end)
    {
        var r = new Rental { VehicleId = v.Id, CustomerId = c.Id, StartDate = start, EndDate = end };
        var result = await Rentals.CreateAsync(r);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        return r;
    }

    public async Task AddAllPhotosAsync(int rentalId, InspectionStage stage)
    {
        foreach (var angle in InspectionService.RequiredAngles)
        {
            using var ms = new MemoryStream(TestImages.Jpeg);
            var (res, _) = await Inspection.AddPhotoAsync(rentalId, stage, angle, ms, "image/jpeg", ms.Length, null, null, null, null);
            Assert.True(res.Succeeded, string.Join(" ", res.Errors));
        }
        if (stage == InspectionStage.Pickup) await AddDocumentsAsync(rentalId);
    }

    public async Task AddDocumentsAsync(int rentalId)
    {
        foreach (var type in Enum.GetValues<DocumentType>())
            Assert.True((await Inspection.AddDocumentAsync(rentalId, type, new MemoryStream(TestImages.Jpeg), null, 7)).Result.Succeeded);
    }

    public async Task SignAsync(int rentalId)
    {
        using var ms = new MemoryStream(TestImages.Png);
        var res = await Inspection.SaveSignatureAsync(rentalId, ms, ms.Length);
        Assert.True(res.Succeeded, string.Join(" ", res.Errors));
    }

    public void Dispose()
    {
        Db.Dispose();
        _conn.Dispose();
        if (Directory.Exists(StorageRoot)) Directory.Delete(StorageRoot, true);
    }
}
