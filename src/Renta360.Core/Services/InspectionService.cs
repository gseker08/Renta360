using Microsoft.EntityFrameworkCore;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;

namespace Renta360.Core.Services;

/// <summary>
/// Teslim ve iade muayenesi: zorunlu açı fotoğrafları, müşteri imzası, hasar işaretleme ve
/// teslim/iade fotoğraflarının açı açı karşılaştırılması.
/// </summary>
public class InspectionService
{
    public static readonly IReadOnlyList<PhotoAngle> RequiredAngles = Enum.GetValues<PhotoAngle>();

    private static readonly HashSet<string> AllowedImageTypes = new(StringComparer.OrdinalIgnoreCase)
        { "image/jpeg", "image/png", "image/webp", "image/heic" };

    public const long MaxPhotoBytes = 15 * 1024 * 1024;

    private readonly AppDbContext _db;
    private readonly IFileStorage _files;
    private readonly TimeProvider _time;

    public InspectionService(AppDbContext db, IFileStorage files, TimeProvider time)
    {
        _db = db;
        _files = files;
        _time = time;
    }

    private DateTime Now => _time.GetLocalNow().DateTime;

    /// <summary>Dosyanın ilk baytlarından gerçek görsel türünü bulur; Content-Type başlığına güvenmez.</summary>
    public static string? DetectImageType(ReadOnlySpan<byte> h)
    {
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return "image/jpeg";
        if (h.Length >= 8 && h[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A })) return "image/png";
        if (h.Length >= 12 && h[..4].SequenceEqual("RIFF"u8) && h[8..12].SequenceEqual("WEBP"u8)) return "image/webp";
        if (h.Length >= 12 && h[4..8].SequenceEqual("ftyp"u8) &&
            (h[8..12].SequenceEqual("heic"u8) || h[8..12].SequenceEqual("heix"u8) || h[8..12].SequenceEqual("mif1"u8))) return "image/heic";
        return null;
    }

    private static async Task<(MemoryStream Buffer, string? Type)> ReadImageAsync(Stream content, long maxBytes)
    {
        var ms = new MemoryStream();
        var buffer = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(buffer)) > 0)
        {
            ms.Write(buffer, 0, read);
            if (ms.Length > maxBytes) break;
        }
        ms.Position = 0;
        return (ms, DetectImageType(ms.GetBuffer().AsSpan(0, (int)Math.Min(ms.Length, 16))));
    }

    private static RentalStatus RequiredStatus(InspectionStage stage) =>
        stage == InspectionStage.Pickup ? RentalStatus.Reserved : RentalStatus.Active;

    public async Task<(OperationResult Result, RentalPhoto? Photo)> AddPhotoAsync(int rentalId, InspectionStage stage, PhotoAngle angle,
        Stream content, string contentType, long length, DateTime? takenAt, double? latitude, double? longitude, int? userId)
    {
        var rental = await _db.Rentals.FindAsync(rentalId);
        if (rental is null) return (OperationResult.Fail("Kiralama bulunamadı."), null);
        if (rental.Status != RequiredStatus(stage))
            return (OperationResult.Fail(stage == InspectionStage.Pickup
                ? "Teslim fotoğrafı yalnızca rezervasyon durumundaki kiralamaya eklenebilir."
                : "İade fotoğrafı yalnızca aktif kiralamaya eklenebilir."), null);
        if (!AllowedImageTypes.Contains(contentType))
            return (OperationResult.Fail("Yalnızca JPEG, PNG, WEBP veya HEIC fotoğraf yüklenebilir."), null);
        if (length <= 0 || length > MaxPhotoBytes)
            return (OperationResult.Fail("Fotoğraf boyutu 15 MB'ı geçemez."), null);

        var (data, detected) = await ReadImageAsync(content, MaxPhotoBytes);
        await using var _ = data;
        if (data.Length > MaxPhotoBytes) return (OperationResult.Fail("Fotoğraf boyutu 15 MB'ı geçemez."), null);
        if (detected is null) return (OperationResult.Fail("Dosya geçerli bir fotoğraf değil."), null);
        contentType = detected;

        var ext = contentType.Split('/')[1].Replace("jpeg", "jpg");
        var path = await _files.SaveAsync($"rentals/{rentalId}/{stage.ToString().ToLowerInvariant()}",
            $"{angle}-{Guid.NewGuid():N}.{ext}", data);

        var existing = await _db.RentalPhotos.FirstOrDefaultAsync(p => p.RentalId == rentalId && p.Stage == stage && p.Angle == angle);
        if (existing is not null)
        {
            _files.Delete(existing.FilePath);
            _db.RentalPhotos.Remove(existing);
        }

        var photo = new RentalPhoto
        {
            RentalId = rentalId,
            Stage = stage,
            Angle = angle,
            FilePath = path,
            ContentType = contentType,
            TakenAt = takenAt ?? Now,
            Latitude = latitude,
            Longitude = longitude,
            UploadedByUserId = userId,
        };
        _db.RentalPhotos.Add(photo);
        await _db.SaveChangesAsync();
        return (OperationResult.Ok(), photo);
    }

    public async Task<List<PhotoAngle>> GetMissingAnglesAsync(int rentalId, InspectionStage stage)
    {
        var taken = await _db.RentalPhotos.Where(p => p.RentalId == rentalId && p.Stage == stage)
            .Select(p => p.Angle).ToListAsync();
        return RequiredAngles.Except(taken).ToList();
    }

    public async Task<OperationResult> SaveSignatureAsync(int rentalId, Stream pngContent, long length)
    {
        var rental = await _db.Rentals.FindAsync(rentalId);
        if (rental is null) return OperationResult.Fail("Kiralama bulunamadı.");
        if (rental.Status != RentalStatus.Reserved) return OperationResult.Fail("İmza yalnızca teslimden önce alınabilir.");
        if (length <= 0 || length > 2 * 1024 * 1024) return OperationResult.Fail("Geçersiz imza dosyası.");

        var (data, detected) = await ReadImageAsync(pngContent, 2 * 1024 * 1024);
        await using var _ = data;
        if (detected != "image/png") return OperationResult.Fail("İmza PNG formatında olmalıdır.");

        if (rental.SignaturePath is not null) _files.Delete(rental.SignaturePath);
        rental.SignaturePath = await _files.SaveAsync($"rentals/{rentalId}", $"signature-{Guid.NewGuid():N}.png", data);
        rental.SignedAt = Now;
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }

    public async Task<(OperationResult Result, DamageRecord? Damage)> AddDamageAsync(int rentalId, InspectionStage stage, PhotoAngle angle,
        string description, DamageSeverity severity, int? photoId)
    {
        var rental = await _db.Rentals.FindAsync(rentalId);
        if (rental is null) return (OperationResult.Fail("Kiralama bulunamadı."), null);
        if (rental.Status != RequiredStatus(stage))
            return (OperationResult.Fail("Hasar yalnızca teslim veya iade sırasında işaretlenebilir."), null);
        if (string.IsNullOrWhiteSpace(description)) return (OperationResult.Fail("Hasar açıklaması zorunludur."), null);
        if (photoId is not null && !await _db.RentalPhotos.AnyAsync(p => p.Id == photoId && p.RentalId == rentalId))
            return (OperationResult.Fail("Fotoğraf bu kiralamaya ait değil."), null);

        var damage = new DamageRecord
        {
            VehicleId = rental.VehicleId,
            RentalId = rentalId,
            Angle = angle,
            Description = description.Trim(),
            Severity = severity,
            DetectedAt = stage,
            PhotoId = photoId,
            CreatedAt = Now,
        };
        _db.Damages.Add(damage);
        await _db.SaveChangesAsync();
        return (OperationResult.Ok(), damage);
    }

    /// <summary>Araçta onarılmamış, bu kiralamadan önce kaydedilmiş hasarlar.</summary>
    public Task<List<DamageRecord>> GetExistingDamagesAsync(int vehicleId, int? excludeRentalId = null) =>
        _db.Damages.Where(d => d.VehicleId == vehicleId && !d.IsRepaired &&
                               (excludeRentalId == null || d.RentalId != excludeRentalId || d.DetectedAt == InspectionStage.Pickup))
            .OrderBy(d => d.Angle).ToListAsync();
}
