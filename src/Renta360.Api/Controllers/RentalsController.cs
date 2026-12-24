using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Renta360.Api.Infrastructure;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;
using Renta360.Core.Services;

namespace Renta360.Api.Controllers;

/// <summary>Kiralamalar, kira sözleşmeleri ve teslim/iade akışı.</summary>
public class RentalsController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly RentalService _rentals;
    private readonly InspectionService _inspection;
    private readonly FileUrlSigner _signer;
    private readonly RentalPdfArchive _pdf;
    private readonly TimeProvider _time;
    private readonly IFileStorage _files;
    private readonly ILogger<RentalsController> _log;

    public RentalsController(AppDbContext db, RentalService rentals, InspectionService inspection,
        FileUrlSigner signer, RentalPdfArchive pdf, TimeProvider time, IFileStorage files, ILogger<RentalsController> log)
    {
        _db = db;
        _rentals = rentals;
        _inspection = inspection;
        _signer = signer;
        _pdf = pdf;
        _time = time;
        _files = files;
        _log = log;
    }

    [HttpGet]
    public async Task<List<RentalSummaryDto>> List([FromQuery] string? q, [FromQuery] RentalStatus? status,
        [FromQuery] bool overdue = false, [FromQuery] int take = 100)
    {
        var query = _db.Rentals.AsNoTracking().Include(r => r.Vehicle).Include(r => r.Customer).Include(r => r.Payments).AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(r => r.ContractNumber.Contains(term) || r.Vehicle!.Plate.Contains(term) ||
                                     r.Customer!.FirstName.Contains(term) || r.Customer.LastName.Contains(term) ||
                                     (r.Customer.CompanyName != null && r.Customer.CompanyName.Contains(term)));
        }
        if (status.HasValue) query = query.Where(r => r.Status == status);
        if (overdue)
        {
            var now = _time.GetLocalNow().DateTime;
            query = query.Where(r => r.Status == RentalStatus.Active && r.EndDate < now);
        }
        var list = await query.OrderByDescending(r => r.StartDate).Take(Math.Clamp(take, 1, 500)).ToListAsync();
        return list.Select(r => r.ToSummary()).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RentalDetailDto>> Get(int id)
    {
        var r = await LoadAsync(id);
        return r is null ? NotFound() : await ToDetailAsync(r);
    }

    /// <summary>Verilen tarihlerde kiralanabilir araçlar.</summary>
    [HttpGet("available-vehicles")]
    public async Task<ActionResult<List<VehicleDto>>> AvailableVehicles([FromQuery] DateTime start, [FromQuery] DateTime end,
        [FromQuery] int? excludeRentalId = null)
    {
        if (end <= start) return Problem("Dönüş tarihi alış tarihinden sonra olmalıdır.");
        var list = await _rentals.GetAvailableVehiclesAsync(start, end, excludeRentalId);
        return list.Select(v => v.ToDto()).ToList();
    }

    [HttpGet("quote")]
    public async Task<ActionResult<PriceQuoteDto>> Quote([FromQuery] int vehicleId, [FromQuery] DateTime start, [FromQuery] DateTime end,
        [FromQuery] decimal? dailyRate, [FromQuery] decimal discount = 0)
    {
        if (end <= start) return Problem("Dönüş tarihi alış tarihinden sonra olmalıdır.");
        var v = await _db.Vehicles.FindAsync(vehicleId);
        if (v is null) return NotFound();
        var rate = dailyRate is > 0 ? dailyRate.Value : v.DailyRate;
        var days = RentalService.CalculateDays(start, end);
        return new PriceQuoteDto(days, rate, rate * days, discount, RentalService.CalculateTotal(rate, days, discount, 0));
    }

    [HttpPost, Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<ActionResult<RentalDetailDto>> Create(CreateRentalRequest request)
    {
        if (request.Discount < 0 || request.Deposit < 0 || request.DailyRate < 0)
            return Problem("Tutarlar negatif olamaz.");
        var rental = new Rental
        {
            CustomerId = request.CustomerId,
            VehicleId = request.VehicleId,
            StartDate = request.StartDate,
            EndDate = request.EndDate,
            PickupLocation = request.PickupLocation,
            ReturnLocation = request.ReturnLocation,
            DailyRate = request.DailyRate ?? 0,
            Discount = request.Discount,
            Deposit = request.Deposit,
            Notes = request.Notes,
        };
        var result = await _rentals.CreateAsync(rental);
        if (!result.Succeeded) return Problem(result);
        return CreatedAtAction(nameof(Get), new { id = rental.Id }, await ToDetailAsync((await LoadAsync(rental.Id))!));
    }

    /// <summary>Rezervasyonu düzenler. Alınmış imza silinir; araç değişirse teslim fotoğrafları da silinir.</summary>
    [HttpPut("{id:int}"), Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<ActionResult<RentalDetailDto>> Update(int id, UpdateRentalRequest request)
    {
        var (result, obsoleteFiles) = await _rentals.UpdateAsync(id, request);
        if (!result.Succeeded) return Problem(result);
        foreach (var path in obsoleteFiles) _files.Delete(path);
        return await ToDetailAsync((await LoadAsync(id))!);
    }

    /// <summary>Uzatma için müsaitlik ve ek tutar.</summary>
    [HttpGet("{id:int}/extension-quote")]
    public async Task<ActionResult<ExtensionQuoteDto>> ExtensionQuote(int id, [FromQuery] DateTime newEndDate)
    {
        var (result, quote) = await _rentals.QuoteExtensionAsync(id, newEndDate);
        return result.Succeeded ? quote! : Problem(result);
    }

    [HttpPost("{id:int}/extend"), Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<ActionResult<RentalDetailDto>> Extend(int id, ExtendRentalRequest request)
    {
        var result = await _rentals.ExtendAsync(id, request.NewEndDate, CurrentUserId);
        return result.Succeeded ? await ToDetailAsync((await LoadAsync(id))!) : Problem(result);
    }

    // ---------- Teslim ----------

    /// <summary>Kimlik veya ehliyet fotoğrafı yükler (multipart/form-data, alan adı: file).</summary>
    [HttpPost("{id:int}/documents")]
    [RequestSizeLimit(InspectionService.MaxPhotoBytes + 1024 * 1024)]
    public async Task<ActionResult<RentalDocumentDto>> UploadDocument(int id, [FromForm] DocumentType type, IFormFile file, [FromForm] DateTime? takenAt)
    {
        if (file is null) return Problem("Fotoğraf dosyası gerekli.");
        await using var stream = file.OpenReadStream();
        var (result, document) = await _inspection.AddDocumentAsync(id, type, stream, takenAt, CurrentUserId);
        return result.Succeeded ? ToDto(document!) : Problem(result);
    }

    /// <summary>Teslim veya iade fotoğrafı yükler (multipart/form-data, alan adı: file).</summary>
    [HttpPost("{id:int}/photos")]
    [RequestSizeLimit(InspectionService.MaxPhotoBytes + 1024 * 1024)]
    public async Task<ActionResult<PhotoDto>> UploadPhoto(int id, [FromForm] InspectionStage stage, [FromForm] PhotoAngle angle,
        IFormFile file, [FromForm] DateTime? takenAt, [FromForm] double? latitude, [FromForm] double? longitude)
    {
        if (file is null) return Problem("Fotoğraf dosyası gerekli.");
        await using var stream = file.OpenReadStream();
        var (result, photo) = await _inspection.AddPhotoAsync(id, stage, angle, stream, file.ContentType ?? "", file.Length,
            takenAt, latitude, longitude, CurrentUserId);
        return result.Succeeded ? photo!.ToDto(_signer) : Problem(result);
    }

    /// <summary>Müşterinin ekranda attığı imzayı PNG olarak yükler (alan adı: file).</summary>
    [HttpPost("{id:int}/signature")]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> UploadSignature(int id, IFormFile file)
    {
        if (file is null) return Problem("İmza dosyası gerekli.");
        await using var stream = file.OpenReadStream();
        var result = await _inspection.SaveSignatureAsync(id, stream, file.Length);
        return result.Succeeded ? NoContent() : Problem(result);
    }

    [HttpPost("{id:int}/damages")]
    public async Task<ActionResult<DamageDto>> AddDamage(int id, AddDamageRequest request)
    {
        var (result, damage) = await _inspection.AddDamageAsync(id, request.Stage, request.Angle, request.Description, request.Severity, request.PhotoId,
            request.MarkX, request.MarkY);
        return result.Succeeded ? damage!.ToDto(_signer) : Problem(result);
    }

    /// <summary>Yanlış girilen hasarı siler; yalnızca teslim veya iade tamamlanmadan önce.</summary>
    [HttpDelete("{id:int}/damages/{damageId:int}")]
    public async Task<IActionResult> DeleteDamage(int id, int damageId)
    {
        var result = await _inspection.DeleteDamageAsync(id, damageId);
        return result.Succeeded ? NoContent() : Problem(result);
    }

    [HttpPost("{id:int}/deliver")]
    public async Task<ActionResult<RentalDetailDto>> Deliver(int id, DeliverRequest request)
    {
        var result = await _rentals.DeliverAsync(id, request.PickupMileage, request.PickupFuel, request.DocumentsChecked, CurrentUserId);
        if (!result.Succeeded) return Problem(result);
        if (request.KabisReported) await SetKabisAsync(id, pickup: true);
        await ArchiveAsync(id, () => _pdf.GetContractAsync(id));
        return await ToDetailAsync((await LoadAsync(id))!);
    }

    // ---------- İade ----------

    /// <summary>Açı açı teslim ve iade fotoğrafları ile o açıdaki hasarlar.</summary>
    [HttpGet("{id:int}/comparison")]
    public async Task<ActionResult<List<ComparisonItemDto>>> Comparison(int id)
    {
        var r = await LoadAsync(id);
        if (r is null) return NotFound();
        var vehicleDamages = await _db.Damages.AsNoTracking()
            .Where(d => d.VehicleId == r.VehicleId && (!d.IsRepaired || d.RentalId == id)).ToListAsync();
        return InspectionService.RequiredAngles.Select(angle => new ComparisonItemDto(
            angle,
            r.Photos.FirstOrDefault(p => p.Stage == InspectionStage.Pickup && p.Angle == angle)?.ToDto(_signer),
            r.Photos.FirstOrDefault(p => p.Stage == InspectionStage.Return && p.Angle == angle)?.ToDto(_signer),
            vehicleDamages.Where(d => d.Angle == angle).Select(d => d.ToDto(_signer)).ToList())).ToList();
    }

    /// <summary>Bir açıda fark olmadığını, kontrol eden kişi ve zamanla kaydeder.</summary>
    [HttpPost("{id:int}/comparison/{angle}/no-difference")]
    public async Task<IActionResult> NoDifference(int id, PhotoAngle angle)
    {
        var result = await _inspection.MarkNoDifferenceAsync(id, angle, CurrentUserId);
        return result.Succeeded ? NoContent() : Problem(result);
    }

    /// <summary>İade tamamlanmadan önce oluşacak tutar ve bakiye.</summary>
    [HttpGet("{id:int}/return-quote")]
    public async Task<ActionResult<ReturnQuoteDto>> ReturnQuote(int id, [FromQuery] DateTime returnDate, [FromQuery] decimal extraCharges = 0)
    {
        var (result, quote) = await _rentals.QuoteReturnAsync(id, returnDate, extraCharges);
        return result.Succeeded ? quote! : Problem(result);
    }

    [HttpPost("{id:int}/return")]
    public async Task<ActionResult<RentalDetailDto>> Return(int id, ReturnRequest request)
    {
        var result = await _rentals.ReturnAsync(id, request.ReturnDate, request.ReturnMileage, request.ReturnFuel,
            request.ExtraCharges, request.ReturnNotes, request.Charges, request.Settlement);
        if (!result.Succeeded) return Problem(result);
        if (request.KabisReported) await SetKabisAsync(id, pickup: false);
        await ArchiveAsync(id, () => _pdf.GetReturnReportAsync(id));
        return await ToDetailAsync((await LoadAsync(id))!);
    }

    [HttpPost("{id:int}/cancel"), Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<ActionResult<RentalDetailDto>> Cancel(int id)
    {
        var result = await _rentals.CancelAsync(id);
        return result.Succeeded ? await ToDetailAsync((await LoadAsync(id))!) : Problem(result);
    }

    [HttpPost("{id:int}/kabis")]
    public async Task<IActionResult> MarkKabis(int id, [FromQuery] InspectionStage stage)
    {
        if (!await _db.Rentals.AnyAsync(r => r.Id == id)) return NotFound();
        await SetKabisAsync(id, stage == InspectionStage.Pickup);
        return NoContent();
    }

    // ---------- Tahsilat ----------

    [HttpPost("{id:int}/payments")]
    public async Task<ActionResult<PaymentDto>> AddPayment(int id, AddPaymentRequest request)
    {
        var payment = new Payment
        {
            RentalId = id,
            Amount = request.Amount,
            Method = request.Method,
            Type = request.Type,
            Description = request.Description,
            Date = _time.GetLocalNow().DateTime,
        };
        var result = await _rentals.AddPaymentAsync(payment);
        return result.Succeeded ? payment.ToDto() : Problem(result);
    }

    /// <summary>Yanlış girilen ödemeyi nedeniyle iptal eder; kayıt silinmez.</summary>
    [HttpPost("{id:int}/payments/{paymentId:int}/void"), Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<ActionResult<RentalDetailDto>> VoidPayment(int id, int paymentId, VoidPaymentRequest request)
    {
        var result = await _rentals.VoidPaymentAsync(id, paymentId, request.Reason, CurrentUserId);
        return result.Succeeded ? await ToDetailAsync((await LoadAsync(id))!) : Problem(result);
    }

    // ---------- Belgeler ----------

    /// <summary>Teslimden önce taslak, sonra teslimde saklanan imzalı sözleşme.</summary>
    [HttpGet("{id:int}/contract.pdf")]
    public async Task<IActionResult> ContractPdf(int id)
    {
        var number = await ContractNumberAsync(id);
        return number is null ? NotFound() : File(await _pdf.GetContractAsync(id), "application/pdf", $"{number}.pdf");
    }

    /// <summary>Tamamlanan kiralamanın iade belgesi.</summary>
    [HttpGet("{id:int}/return.pdf")]
    public async Task<IActionResult> ReturnPdf(int id)
    {
        var number = await ContractNumberAsync(id);
        if (number is null) return NotFound();
        return await _pdf.GetReturnReportAsync(id) is { } bytes
            ? File(bytes, "application/pdf", $"{number}-iade.pdf")
            : Problem("İade belgesi, araç iade alındıktan sonra oluşur.");
    }

    // ---------- Yardımcılar ----------

    private Task<string?> ContractNumberAsync(int id) =>
        _db.Rentals.Where(r => r.Id == id).Select(r => r.ContractNumber).FirstOrDefaultAsync();

    /// <summary>
    /// Teslim veya iade kaydedildikten sonra belgeyi saklar. Belge üretilemezse işlem geri alınmaz;
    /// belge ilk indirmede yeniden üretilir.
    /// </summary>
    private async Task ArchiveAsync(int id, Func<Task> archive)
    {
        try { await archive(); }
        catch (Exception ex) { _log.LogError(ex, "Kiralama {RentalId} belgesi saklanamadı.", id); }
    }

    private RentalDocumentDto ToDto(RentalDocument d) => new(d.Id, d.Type, d.TakenAt, _signer.DocumentUrl(d.Id));

    private Task<Rental?> LoadAsync(int id) => _db.Rentals.AsNoTracking()
        .Include(r => r.Vehicle).Include(r => r.Customer)
        .Include(r => r.Payments).Include(r => r.Photos).Include(r => r.Damages)
        .Include(r => r.Charges).Include(r => r.Extensions).Include(r => r.Documents)
        .AsSplitQuery()
        .FirstOrDefaultAsync(r => r.Id == id);

    private async Task<RentalDetailDto> ToDetailAsync(Rental r)
    {
        var missingPickup = InspectionService.RequiredAngles.Except(r.Photos.Where(p => p.Stage == InspectionStage.Pickup).Select(p => p.Angle)).ToList();
        var missingReturn = InspectionService.RequiredAngles.Except(r.Photos.Where(p => p.Stage == InspectionStage.Return).Select(p => p.Angle)).ToList();
        var userIds = r.Extensions.Select(e => e.CreatedByUserId).Append(r.DocumentsCheckedByUserId).OfType<int>().Distinct().ToList();
        var names = userIds.Count == 0 ? new Dictionary<int, string>()
            : await _db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
        string? Name(int? userId) => userId is { } uid ? names.GetValueOrDefault(uid) : null;
        // Teslimden sonra kimlik fotoğraflarını yalnızca yönetici ve ofis görür.
        var showDocuments = r.Status == RentalStatus.Reserved || !User.IsInRole(nameof(UserRole.Field));
        return new RentalDetailDto(
            r.ToSummary(), r.Vehicle!.ToDto(), r.Customer!.ToDto(),
            r.PickupMileage, r.ReturnMileage, r.PickupFuel, r.ReturnFuel,
            r.DailyRate, r.Days, r.Discount, r.ExtraCharges, r.Deposit,
            r.PaidAmount, r.DepositHeld, r.Notes, r.ReturnNotes,
            r.SignaturePath is not null, r.SignedAt, r.KabisPickupReported, r.KabisReturnReported,
            r.Payments.OrderBy(p => p.Date).Select(p => p.ToDto()).ToList(),
            r.Photos.OrderBy(p => p.Stage).ThenBy(p => p.Angle).Select(p => p.ToDto(_signer)).ToList(),
            r.Damages.OrderBy(d => d.CreatedAt).Select(d => d.ToDto(_signer)).ToList(),
            missingPickup, missingReturn,
            r.Charges.Select(c => new ChargeDto(c.Type, c.Amount, c.Description)).ToList(),
            r.Extensions.OrderBy(e => e.CreatedAt)
                .Select(e => new ExtensionDto(e.Id, e.PreviousEndDate, e.NewEndDate, e.AddedAmount, e.CreatedAt, Name(e.CreatedByUserId))).ToList(),
            showDocuments ? r.Documents.OrderBy(d => d.Type).Select(ToDto).ToList() : new List<RentalDocumentDto>(),
            r.DocumentsCheckedAt, Name(r.DocumentsCheckedByUserId));
    }

    private async Task SetKabisAsync(int id, bool pickup)
    {
        var r = await _db.Rentals.FindAsync(id);
        if (r is null) return;
        if (pickup) r.KabisPickupReported = true; else r.KabisReturnReported = true;
        await _db.SaveChangesAsync();
    }
}
