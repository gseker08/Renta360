using Microsoft.EntityFrameworkCore;
using Renta360.Core.Data;
using Renta360.Core.Domain;
using Renta360.Contracts;

namespace Renta360.Core.Services;

/// <summary>
/// Kiralama iş kuralları: müsaitlik kontrolü, ücret hesabı, sözleşme numarası,
/// teslim, iade ve iptal akışları.
/// </summary>
public class RentalService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _time;

    public RentalService(AppDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    private DateTime Now => _time.GetLocalNow().DateTime;

    /// <summary>Kiralama gün sayısı: başlayan her 24 saat bir gün sayılır, en az 1 gün.</summary>
    public static int CalculateDays(DateTime start, DateTime end)
    {
        var hours = (end - start).TotalHours;
        return Math.Max(1, (int)Math.Ceiling(hours / 24.0 - 0.0001));
    }

    public static decimal CalculateTotal(decimal dailyRate, int days, decimal discount, decimal extraCharges)
        => Math.Max(0, dailyRate * days - discount + extraCharges);

    /// <summary>Araç verilen aralıkta başka bir rezervasyon/aktif kiralama ile çakışıyor mu?</summary>
    public async Task<bool> IsVehicleAvailableAsync(int vehicleId, DateTime start, DateTime end, int? excludeRentalId = null)
    {
        return !await _db.Rentals.AnyAsync(r =>
            r.VehicleId == vehicleId &&
            r.Id != (excludeRentalId ?? 0) &&
            (r.Status == RentalStatus.Reserved || r.Status == RentalStatus.Active) &&
            r.StartDate < end && start < r.EndDate);
    }

    public async Task<List<Vehicle>> GetAvailableVehiclesAsync(DateTime start, DateTime end)
    {
        return await _db.Vehicles
            .Where(v => v.Status != VehicleStatus.Maintenance && v.Status != VehicleStatus.OutOfService)
            .Where(v => !v.Rentals.Any(r =>
                (r.Status == RentalStatus.Reserved || r.Status == RentalStatus.Active) &&
                r.StartDate < end && start < r.EndDate))
            .OrderBy(v => v.Plate)
            .ToListAsync();
    }

    public async Task<string> GenerateContractNumberAsync()
    {
        var prefix = $"R360-{Now:yyyyMM}-";
        var last = await _db.Rentals
            .Where(r => r.ContractNumber.StartsWith(prefix))
            .OrderByDescending(r => r.ContractNumber)
            .Select(r => r.ContractNumber)
            .FirstOrDefaultAsync();
        var next = last is null ? 1 : int.Parse(last[prefix.Length..]) + 1;
        return $"{prefix}{next:D4}";
    }

    /// <summary>Yeni kiralama oluşturur. deliverNow=true ise araç hemen teslim edilir (Aktif).</summary>
    public async Task<OperationResult> CreateAsync(Rental rental, bool deliverNow)
    {
        var result = new OperationResult();
        if (rental.EndDate <= rental.StartDate)
            result.Errors.Add("Dönüş tarihi alış tarihinden sonra olmalıdır.");

        var vehicle = await _db.Vehicles.FindAsync(rental.VehicleId);
        var customer = await _db.Customers.FindAsync(rental.CustomerId);
        if (vehicle is null) result.Errors.Add("Araç bulunamadı.");
        if (customer is null) result.Errors.Add("Müşteri bulunamadı.");
        if (!result.Succeeded) return result;

        if (customer!.IsBlacklisted)
            result.Errors.Add("Bu müşteri kara listede, kiralama yapılamaz.");
        if (vehicle!.Status is VehicleStatus.Maintenance or VehicleStatus.OutOfService)
            result.Errors.Add($"Araç şu an kiralanamaz durumda ({vehicle.Status.GetDisplayName()}).");
        if (deliverNow && vehicle.Status == VehicleStatus.Rented)
            result.Errors.Add("Araç şu an başka bir müşteride.");
        if (result.Succeeded && !await IsVehicleAvailableAsync(rental.VehicleId, rental.StartDate, rental.EndDate))
            result.Errors.Add("Araç seçilen tarihlerde başka bir kiralama veya rezervasyonla çakışıyor.");
        if (!result.Succeeded) return result;

        if (rental.DailyRate <= 0) rental.DailyRate = vehicle.DailyRate;
        rental.Days = CalculateDays(rental.StartDate, rental.EndDate);
        rental.TotalAmount = CalculateTotal(rental.DailyRate, rental.Days, rental.Discount, rental.ExtraCharges);
        rental.ContractNumber = await GenerateContractNumberAsync();
        rental.CreatedAt = Now;

        if (deliverNow)
        {
            rental.Status = RentalStatus.Active;
            rental.PickupMileage ??= vehicle.Mileage;
            rental.PickupFuel ??= FuelLevel.Full;
            vehicle.Status = VehicleStatus.Rented;
        }
        else
        {
            rental.Status = RentalStatus.Reserved;
        }

        _db.Rentals.Add(rental);
        await _db.SaveChangesAsync();
        return result;
    }

    /// <summary>Rezervasyondaki aracı müşteriye teslim eder.</summary>
    public async Task<OperationResult> DeliverAsync(int rentalId, int pickupMileage, FuelLevel pickupFuel)
    {
        var rental = await _db.Rentals.Include(r => r.Vehicle).Include(r => r.Customer).FirstOrDefaultAsync(r => r.Id == rentalId);
        if (rental is null) return OperationResult.Fail("Kiralama bulunamadı.");
        if (rental.Status != RentalStatus.Reserved) return OperationResult.Fail("Yalnızca rezervasyon durumundaki kiralamalar teslim edilebilir.");
        if (rental.Customer!.IsBlacklisted) return OperationResult.Fail("Müşteri kara listede, teslim yapılamaz.");
        var vehicle = rental.Vehicle!;
        if (vehicle.Status != VehicleStatus.Available)
            return OperationResult.Fail($"Araç teslime uygun değil ({vehicle.Status.GetDisplayName()}).");
        if (pickupMileage < vehicle.Mileage)
            return OperationResult.Fail($"Çıkış km, aracın mevcut km'sinden ({vehicle.Mileage:N0}) küçük olamaz.");

        rental.Status = RentalStatus.Active;
        rental.PickupMileage = pickupMileage;
        rental.PickupFuel = pickupFuel;
        vehicle.Mileage = pickupMileage;
        vehicle.Status = VehicleStatus.Rented;
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }

    /// <summary>
    /// Aracı iade alır. Ücret gerçek kullanım süresine göre yeniden hesaplanır
    /// (geç iadede eksik günler eklenir, erken iadede kullanılan gün kadar ücret alınır).
    /// </summary>
    public async Task<OperationResult> ReturnAsync(int rentalId, DateTime returnDate, int returnMileage, FuelLevel returnFuel,
        decimal extraCharges, string? returnNotes)
    {
        var rental = await _db.Rentals.Include(r => r.Vehicle).FirstOrDefaultAsync(r => r.Id == rentalId);
        if (rental is null) return OperationResult.Fail("Kiralama bulunamadı.");
        if (rental.Status != RentalStatus.Active) return OperationResult.Fail("Yalnızca aktif kiralamalar iade alınabilir.");
        if (returnDate <= rental.StartDate) return OperationResult.Fail("İade tarihi alış tarihinden sonra olmalıdır.");
        if (returnMileage < (rental.PickupMileage ?? 0)) return OperationResult.Fail("Dönüş km, çıkış km'sinden küçük olamaz.");
        if (extraCharges < 0) return OperationResult.Fail("Ek ücret negatif olamaz.");

        rental.ActualReturnDate = returnDate;
        rental.ReturnMileage = returnMileage;
        rental.ReturnFuel = returnFuel;
        rental.ExtraCharges = extraCharges;
        rental.ReturnNotes = returnNotes;
        rental.Days = CalculateDays(rental.StartDate, returnDate);
        rental.TotalAmount = CalculateTotal(rental.DailyRate, rental.Days, rental.Discount, rental.ExtraCharges);
        rental.Status = RentalStatus.Completed;

        var vehicle = rental.Vehicle!;
        vehicle.Mileage = returnMileage;
        vehicle.Status = VehicleStatus.Available;
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }

    public async Task<OperationResult> CancelAsync(int rentalId)
    {
        var rental = await _db.Rentals.FindAsync(rentalId);
        if (rental is null) return OperationResult.Fail("Kiralama bulunamadı.");
        if (rental.Status != RentalStatus.Reserved) return OperationResult.Fail("Yalnızca rezervasyonlar iptal edilebilir.");
        rental.Status = RentalStatus.Cancelled;
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }

    public async Task<OperationResult> AddPaymentAsync(Payment payment)
    {
        var rental = await _db.Rentals.FindAsync(payment.RentalId);
        if (rental is null) return OperationResult.Fail("Kiralama bulunamadı.");
        if (rental.Status == RentalStatus.Cancelled) return OperationResult.Fail("İptal edilmiş kiralamaya ödeme girilemez.");
        if (payment.Amount <= 0) return OperationResult.Fail("Tutar sıfırdan büyük olmalıdır.");
        _db.Payments.Add(payment);
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }
}
