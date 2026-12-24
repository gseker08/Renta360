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

    public RentalService(AppDbContext db, TimeProvider time, RentalOptions? options = null)
    {
        _db = db;
        _time = time;
        _options = options ?? new RentalOptions();
    }

    private readonly RentalOptions _options;

    private DateTime Now => _time.GetLocalNow().DateTime;

    /// <summary>Kiralama gün sayısı: başlayan her 24 saat bir gün sayılır, en az 1 gün.</summary>
    public static int CalculateDays(DateTime start, DateTime end)
    {
        var hours = (end - start).TotalHours;
        return Math.Max(1, (int)Math.Ceiling(hours / 24.0 - 0.0001));
    }

    public static decimal CalculateTotal(decimal dailyRate, int days, decimal discount, decimal extraCharges)
        => Math.Max(0, dailyRate * days - discount + extraCharges);

    /// <summary>
    /// Araç verilen aralıkta boş mu? Dönüşü geciken araç, iade alınana kadar bütün tarihlerde dolu sayılır.
    /// </summary>
    public async Task<bool> IsVehicleAvailableAsync(int vehicleId, DateTime start, DateTime end, int? excludeRentalId = null)
    {
        var now = Now;
        return !await _db.Rentals.AnyAsync(r =>
            r.VehicleId == vehicleId &&
            r.Id != (excludeRentalId ?? 0) &&
            (r.Status == RentalStatus.Reserved || r.Status == RentalStatus.Active) &&
            r.StartDate < end && (start < r.EndDate || (r.Status == RentalStatus.Active && r.EndDate < now)));
    }

    /// <param name="excludeRentalId">Düzenlenen rezervasyon; kendi aracı dolu görünmesin.</param>
    public async Task<List<Vehicle>> GetAvailableVehiclesAsync(DateTime start, DateTime end, int? excludeRentalId = null)
    {
        var now = Now;
        var exclude = excludeRentalId ?? 0;
        return await _db.Vehicles
            .Where(v => v.Status != VehicleStatus.Maintenance && v.Status != VehicleStatus.OutOfService)
            .Where(v => !v.Rentals.Any(r => r.Id != exclude &&
                (r.Status == RentalStatus.Reserved || r.Status == RentalStatus.Active) &&
                r.StartDate < end && (start < r.EndDate || (r.Status == RentalStatus.Active && r.EndDate < now))))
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

    /// <summary>
    /// Yeni kiralama (rezervasyon) oluşturur. Araç müşteriye <see cref="DeliverAsync"/> ile,
    /// fotoğraf ve imza alındıktan sonra teslim edilir.
    /// </summary>
    public async Task<OperationResult> CreateAsync(Rental rental)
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
        if (result.Succeeded && !await IsVehicleAvailableAsync(rental.VehicleId, rental.StartDate, rental.EndDate))
            result.Errors.Add("Araç seçilen tarihlerde başka bir kiralama veya rezervasyonla çakışıyor.");
        if (!result.Succeeded) return result;

        if (rental.DailyRate <= 0) rental.DailyRate = vehicle.DailyRate;
        rental.Days = CalculateDays(rental.StartDate, rental.EndDate);
        rental.TotalAmount = CalculateTotal(rental.DailyRate, rental.Days, rental.Discount, rental.ExtraCharges);
        rental.ContractNumber = await GenerateContractNumberAsync();
        rental.CreatedAt = Now;

        rental.Status = RentalStatus.Reserved;

        _db.Rentals.Add(rental);
        await _db.SaveChangesAsync();
        return result;
    }

    /// <summary>Rezervasyondaki aracı müşteriye teslim eder.</summary>
    public async Task<OperationResult> DeliverAsync(int rentalId, int pickupMileage, FuelLevel pickupFuel,
        bool documentsChecked = true, int? userId = null)
    {
        var rental = await _db.Rentals.Include(r => r.Vehicle).Include(r => r.Customer).FirstOrDefaultAsync(r => r.Id == rentalId);
        if (rental is null) return OperationResult.Fail("Kiralama bulunamadı.");
        if (rental.Status != RentalStatus.Reserved) return OperationResult.Fail("Yalnızca rezervasyon durumundaki kiralamalar teslim edilebilir.");
        if (rental.Customer!.IsBlacklisted) return OperationResult.Fail("Müşteri kara listede, teslim yapılamaz.");
        var vehicle = rental.Vehicle!;
        if (vehicle.Status != VehicleStatus.Available)
            return OperationResult.Fail($"Araç teslime uygun değil ({vehicle.Status.GetDisplayName()}).");
        if (!Enum.IsDefined(pickupFuel)) return OperationResult.Fail("Geçerli bir yakıt seviyesi seçin.");
        if (pickupMileage < vehicle.Mileage)
            return OperationResult.Fail($"Çıkış km, aracın mevcut km'sinden ({vehicle.Mileage:N0}) küçük olamaz.");
        if (_options.RequireInspection)
        {
            var missing = await MissingAnglesAsync(rentalId, InspectionStage.Pickup);
            if (missing.Count > 0)
                return OperationResult.Fail($"Eksik teslim fotoğrafları: {string.Join(", ", missing.Select(a => a.GetDisplayName()))}.");
            if (rental.SignaturePath is null)
                return OperationResult.Fail("Müşteri imzası alınmadan teslim yapılamaz.");
            if (!documentsChecked)
                return OperationResult.Fail("Kimlik ve ehliyetin aslı görülmeden teslim yapılamaz.");
            // Ayar kaydedilmemişse varsayılan geçerlidir: fotoğraf zorunlu.
            if (!await _db.CompanySettings.AnyAsync(s => !s.RequireDocumentPhotos))
            {
                var taken = await _db.RentalDocuments.Where(d => d.RentalId == rentalId).Select(d => d.Type).ToListAsync();
                var missingDocs = Enum.GetValues<DocumentType>().Except(taken).ToList();
                if (missingDocs.Count > 0)
                    return OperationResult.Fail($"Eksik belge fotoğrafları: {string.Join(", ", missingDocs.Select(d => d.GetDisplayName()))}.");
            }
        }

        rental.Status = RentalStatus.Active;
        rental.PickupMileage = pickupMileage;
        rental.PickupFuel = pickupFuel;
        if (documentsChecked)
        {
            rental.DocumentsCheckedAt = Now;
            rental.DocumentsCheckedByUserId = userId;
        }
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
        decimal extraCharges, string? returnNotes, IReadOnlyList<ChargeDto>? charges = null, SettlementRequest? settlement = null)
    {
        var rental = await _db.Rentals.Include(r => r.Vehicle).Include(r => r.Payments).FirstOrDefaultAsync(r => r.Id == rentalId);
        if (rental is null) return OperationResult.Fail("Kiralama bulunamadı.");
        if (rental.Status != RentalStatus.Active) return OperationResult.Fail("Yalnızca aktif kiralamalar iade alınabilir.");
        if (returnDate <= rental.StartDate) return OperationResult.Fail("İade tarihi alış tarihinden sonra olmalıdır.");
        if (!Enum.IsDefined(returnFuel)) return OperationResult.Fail("Geçerli bir yakıt seviyesi seçin.");
        if (returnMileage < (rental.PickupMileage ?? 0)) return OperationResult.Fail("Dönüş km, çıkış km'sinden küçük olamaz.");
        if (extraCharges < 0 || charges?.Any(c => c.Amount < 0) == true) return OperationResult.Fail("Ek ücret negatif olamaz.");
        if (charges?.Any(c => !Enum.IsDefined(c.Type)) == true) return OperationResult.Fail("Geçerli bir ek ücret türü seçin.");
        if (charges?.Any(c => c.Description?.Trim().Length > 300) == true) return OperationResult.Fail("Ek ücret notu en fazla 300 karakter olabilir.");
        // Kalemler gönderildiyse toplam onlardan hesaplanır; yalnızca toplam gönderen istemci için tek "Diğer" kalemi yazılır.
        var items = charges is { Count: > 0 } ? charges.Where(c => c.Amount > 0).ToList()
            : extraCharges > 0 ? new List<ChargeDto> { new(ChargeType.Other, extraCharges, null) }
            : new List<ChargeDto>();
        extraCharges = items.Sum(c => c.Amount);
        if (_options.RequireInspection)
        {
            var missing = await MissingAnglesAsync(rentalId, InspectionStage.Return);
            if (missing.Count > 0)
                return OperationResult.Fail($"Eksik iade fotoğrafları: {string.Join(", ", missing.Select(a => a.GetDisplayName()))}.");
        }

        var days = CalculateDays(rental.StartDate, returnDate);
        var total = CalculateTotal(rental.DailyRate, days, rental.Discount, extraCharges);
        if (settlement is not null && ValidateSettlement(settlement, rental, total) is { } error) return OperationResult.Fail(error);

        rental.ActualReturnDate = returnDate;
        rental.ReturnMileage = returnMileage;
        rental.ReturnFuel = returnFuel;
        rental.ExtraCharges = extraCharges;
        rental.ReturnNotes = returnNotes;
        rental.Days = days;
        rental.TotalAmount = total;
        rental.Charges.AddRange(items.Select(c => new RentalCharge
        {
            Type = c.Type,
            Amount = c.Amount,
            Description = string.IsNullOrWhiteSpace(c.Description) ? null : c.Description.Trim(),
        }));
        if (settlement is not null) AddSettlementPayments(rental, settlement);
        rental.Status = RentalStatus.Completed;

        var vehicle = rental.Vehicle!;
        vehicle.Mileage = returnMileage;
        vehicle.Status = VehicleStatus.Available;
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }

    private static string? ValidateSettlement(SettlementRequest s, Rental rental, decimal total)
    {
        if (s.DepositOffset < 0 || s.Payment < 0 || s.DepositRefund < 0) return "Tutarlar negatif olamaz.";
        if (s.Payment > 0 && !IsCollectable(s.PaymentMethod) || s.DepositRefund > 0 && !IsCollectable(s.RefundMethod))
            return "Geçerli bir ödeme yöntemi seçin.";
        if (s.DepositOffset + s.DepositRefund > rental.DepositHeld)
            return $"Tutulan depozitodan ({Money(rental.DepositHeld)}) fazlası kullanılamaz.";
        var balance = Math.Max(0, total - rental.PaidAmount);
        if (s.DepositOffset + s.Payment > balance) return $"Kalan tutardan ({Money(balance)}) fazlası tahsil edilemez.";
        return null;
    }

    private void AddSettlementPayments(Rental rental, SettlementRequest s)
    {
        void Add(decimal amount, PaymentType type, PaymentMethod method, string? description = null)
        {
            if (amount > 0)
                rental.Payments.Add(new Payment { Amount = amount, Type = type, Method = method, Date = Now, Description = description });
        }

        // Mahsup iki harekettir: depozito kapanır, aynı tutar kira tahsilatı olur.
        Add(s.DepositOffset, PaymentType.DepositRefund, PaymentMethod.DepositOffset, "Borca sayıldı");
        Add(s.DepositOffset, PaymentType.Rental, PaymentMethod.DepositOffset, "Depozitodan");
        Add(s.Payment, PaymentType.Rental, s.PaymentMethod);
        Add(s.DepositRefund, PaymentType.DepositRefund, s.RefundMethod);
    }

    private static bool IsCollectable(PaymentMethod method) => Enum.IsDefined(method) && method != PaymentMethod.DepositOffset;

    private static string Money(decimal value) => value.ToString("N2", System.Globalization.CultureInfo.GetCultureInfo("tr-TR")) + " TL";

    /// <summary>İade tamamlanmadan önce oluşacak hesap.</summary>
    public async Task<(OperationResult Result, ReturnQuoteDto? Quote)> QuoteReturnAsync(int rentalId, DateTime returnDate, decimal extraCharges)
    {
        var rental = await _db.Rentals.AsNoTracking().Include(r => r.Payments).FirstOrDefaultAsync(r => r.Id == rentalId);
        if (rental is null) return (OperationResult.Fail("Kiralama bulunamadı."), null);
        if (rental.Status != RentalStatus.Active) return (OperationResult.Fail("Yalnızca aktif kiralamalar iade alınabilir."), null);
        if (returnDate <= rental.StartDate) return (OperationResult.Fail("İade tarihi alış tarihinden sonra olmalıdır."), null);
        if (extraCharges < 0) return (OperationResult.Fail("Ek ücret negatif olamaz."), null);

        var days = CalculateDays(rental.StartDate, returnDate);
        var total = CalculateTotal(rental.DailyRate, days, rental.Discount, extraCharges);
        return (OperationResult.Ok(), new ReturnQuoteDto(days, rental.DailyRate * days, rental.Discount, extraCharges, total,
            rental.PaidAmount, total - rental.PaidAmount, rental.DepositHeld));
    }

    /// <summary>
    /// Rezervasyonu değiştirir. Müşteri eski koşulları imzaladığı için alınmış imza silinir;
    /// araç değişirse eski aracın teslim fotoğrafları da silinir.
    /// </summary>
    /// <returns>Silinecek dosyalar. Kayıt tamamlandıktan sonra diskten kaldırılmalıdır.</returns>
    public async Task<(OperationResult Result, List<string> ObsoleteFiles)> UpdateAsync(int rentalId, UpdateRentalRequest request)
    {
        var obsolete = new List<string>();
        (OperationResult, List<string>) Fail(string message) => (OperationResult.Fail(message), new List<string>());

        var rental = await _db.Rentals.Include(r => r.Photos).Include(r => r.Damages).FirstOrDefaultAsync(r => r.Id == rentalId);
        if (rental is null) return Fail("Kiralama bulunamadı.");
        if (rental.Status != RentalStatus.Reserved) return Fail("Yalnızca rezervasyonlar düzenlenebilir.");
        if (request.EndDate <= request.StartDate) return Fail("Dönüş tarihi alış tarihinden sonra olmalıdır.");
        if (request.DailyRate <= 0) return Fail("Günlük ücret sıfırdan büyük olmalıdır.");
        if (request.Discount < 0 || request.Deposit < 0) return Fail("Tutarlar negatif olamaz.");

        var vehicleChanged = rental.VehicleId != request.VehicleId;
        if (vehicleChanged)
        {
            var vehicle = await _db.Vehicles.FindAsync(request.VehicleId);
            if (vehicle is null) return Fail("Araç bulunamadı.");
            if (vehicle.Status is VehicleStatus.Maintenance or VehicleStatus.OutOfService)
                return Fail($"Araç şu an kiralanamaz durumda ({vehicle.Status.GetDisplayName()}).");
        }
        var datesChanged = rental.StartDate != request.StartDate || rental.EndDate != request.EndDate;
        if ((vehicleChanged || datesChanged) &&
            !await IsVehicleAvailableAsync(request.VehicleId, request.StartDate, request.EndDate, rentalId))
            return Fail("Araç seçilen tarihlerde başka bir kiralama veya rezervasyonla çakışıyor.");

        if (vehicleChanged)
        {
            obsolete.AddRange(rental.Photos.Select(p => p.FilePath));
            _db.RentalPhotos.RemoveRange(rental.Photos);
            // Hasar eski araca aittir: orada açık kalır, bu kiralamadan ayrılır.
            foreach (var d in rental.Damages)
            {
                d.RentalId = null;
                d.PhotoId = null;
                d.MarkX = d.MarkY = null;
            }
        }
        if (rental.SignaturePath is not null) obsolete.Add(rental.SignaturePath);
        rental.SignaturePath = null;
        rental.SignedAt = null;

        rental.VehicleId = request.VehicleId;
        rental.StartDate = request.StartDate;
        rental.EndDate = request.EndDate;
        rental.PickupLocation = request.PickupLocation;
        rental.ReturnLocation = request.ReturnLocation;
        rental.DailyRate = request.DailyRate;
        rental.Discount = request.Discount;
        rental.Deposit = request.Deposit;
        rental.Notes = request.Notes;
        rental.Days = CalculateDays(rental.StartDate, rental.EndDate);
        rental.TotalAmount = CalculateTotal(rental.DailyRate, rental.Days, rental.Discount, rental.ExtraCharges);
        await _db.SaveChangesAsync();
        return (OperationResult.Ok(), obsolete);
    }

    /// <summary>Uzatmanın mümkün olup olmadığını ve ek tutarı hesaplar; kayıt yapmaz.</summary>
    public async Task<(OperationResult Result, ExtensionQuoteDto? Quote)> QuoteExtensionAsync(int rentalId, DateTime newEndDate)
    {
        var rental = await _db.Rentals.AsNoTracking().FirstOrDefaultAsync(r => r.Id == rentalId);
        if (rental is null) return (OperationResult.Fail("Kiralama bulunamadı."), null);
        if (rental.Status != RentalStatus.Active) return (OperationResult.Fail("Yalnızca kiradaki araçların süresi uzatılabilir."), null);

        var next = await _db.Rentals
            .Where(r => r.VehicleId == rental.VehicleId && r.Id != rentalId && r.Status == RentalStatus.Reserved && r.EndDate > rental.EndDate)
            .OrderBy(r => r.StartDate).Select(r => (DateTime?)r.StartDate).FirstOrDefaultAsync();
        var error = newEndDate <= rental.EndDate ? "Yeni dönüş, planlanan dönüşten sonra olmalıdır."
            : newEndDate <= Now ? "Yeni dönüş ileri bir tarih olmalıdır."
            : next < newEndDate ? $"Araç {next:dd.MM.yyyy HH:mm} için rezerve edilmiş."
            : null;
        var days = CalculateDays(rental.StartDate, newEndDate);
        var total = CalculateTotal(rental.DailyRate, days, rental.Discount, rental.ExtraCharges);
        return (OperationResult.Ok(), new ExtensionQuoteDto(error is null, error, next, days, days - rental.Days, total - rental.TotalAmount, total));
    }

    /// <summary>Kiradaki aracın dönüş tarihini ileri alır ve uzatmayı kaydeder.</summary>
    public async Task<OperationResult> ExtendAsync(int rentalId, DateTime newEndDate, int? userId)
    {
        var (result, quote) = await QuoteExtensionAsync(rentalId, newEndDate);
        if (!result.Succeeded) return result;
        if (!quote!.IsAvailable) return OperationResult.Fail(quote.Error!);

        var rental = (await _db.Rentals.FindAsync(rentalId))!;
        _db.RentalExtensions.Add(new RentalExtension
        {
            RentalId = rentalId,
            PreviousEndDate = rental.EndDate,
            NewEndDate = newEndDate,
            AddedAmount = quote.AddedAmount,
            CreatedAt = Now,
            CreatedByUserId = userId,
        });
        rental.EndDate = newEndDate;
        rental.Days = quote.Days;
        rental.TotalAmount = quote.NewTotal;
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }

    private async Task<List<PhotoAngle>> MissingAnglesAsync(int rentalId, InspectionStage stage)
    {
        var taken = await _db.RentalPhotos.Where(p => p.RentalId == rentalId && p.Stage == stage)
            .Select(p => p.Angle).ToListAsync();
        return InspectionService.RequiredAngles.Except(taken).ToList();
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
        var rental = await _db.Rentals.Include(r => r.Payments).FirstOrDefaultAsync(r => r.Id == payment.RentalId);
        if (rental is null) return OperationResult.Fail("Kiralama bulunamadı.");
        if (payment.Amount <= 0) return OperationResult.Fail("Tutar sıfırdan büyük olmalıdır.");
        if (!Enum.IsDefined(payment.Type)) return OperationResult.Fail("Geçerli bir ödeme türü seçin.");
        if (!IsCollectable(payment.Method)) return OperationResult.Fail("Geçerli bir ödeme yöntemi seçin.");
        var isRefund = payment.Type is PaymentType.DepositRefund or PaymentType.RentalRefund;
        if (rental.Status == RentalStatus.Cancelled && !isRefund)
            return OperationResult.Fail("İptal edilmiş kiralamaya yalnızca iade girilebilir.");
        if (payment.Type == PaymentType.DepositRefund && payment.Amount > rental.DepositHeld)
            return OperationResult.Fail($"Tutulan depozitodan ({Money(rental.DepositHeld)}) fazlası iade edilemez.");
        if (payment.Type == PaymentType.RentalRefund && payment.Amount > rental.PaidAmount)
            return OperationResult.Fail($"Tahsil edilen tutardan ({Money(rental.PaidAmount)}) fazlası iade edilemez.");
        _db.Payments.Add(payment);
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }

    /// <summary>Yanlış girilen ödemeyi iptal eder. Kayıt nedeniyle birlikte durur ama hesaplara katılmaz.</summary>
    public async Task<OperationResult> VoidPaymentAsync(int rentalId, int paymentId, string? reason, int? userId)
    {
        var rental = await _db.Rentals.Include(r => r.Payments).FirstOrDefaultAsync(r => r.Id == rentalId);
        var payment = rental?.Payments.FirstOrDefault(p => p.Id == paymentId);
        if (payment is null) return OperationResult.Fail("Ödeme bulunamadı.");
        if (payment.VoidedAt is not null) return OperationResult.Fail("Bu ödeme zaten iptal edilmiş.");
        if (payment.Method == PaymentMethod.DepositOffset) return OperationResult.Fail("Depozito mahsubu tek başına iptal edilemez.");
        if (string.IsNullOrWhiteSpace(reason)) return OperationResult.Fail("İptal nedeni zorunludur.");
        if (reason.Trim().Length > 300) return OperationResult.Fail("İptal nedeni en fazla 300 karakter olabilir.");

        payment.VoidedAt = Now;
        if (rental!.DepositHeld < 0 || rental.PaidAmount < 0)
        {
            payment.VoidedAt = null;
            return OperationResult.Fail("Bu tutarın iadesi girilmiş. Önce iade kaydını iptal edin.");
        }
        payment.VoidedByUserId = userId;
        payment.VoidReason = reason.Trim();
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }
}

public class RentalOptions
{
    /// <summary>Teslim ve iadede 9 açı fotoğrafı ve teslimde imza zorunlu olsun mu?</summary>
    public bool RequireInspection { get; set; } = true;
}
