using Microsoft.EntityFrameworkCore;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;
using Renta360.Core.Services;

namespace Renta360.Api.Infrastructure;

/// <summary>
/// Sözleşme ve iade belgesini bir kez üretip saklar. İmzalı sözleşme teslimde donar; sonraki uzatma,
/// iade veya ayar değişikliği indirilen belgeyi değiştirmez.
/// </summary>
public class RentalPdfArchive
{
    private readonly AppDbContext _db;
    private readonly IFileStorage _files;
    private readonly ContractPdfGenerator _pdf;
    private readonly CompanySettingsService _company;

    public RentalPdfArchive(AppDbContext db, IFileStorage files, ContractPdfGenerator pdf, CompanySettingsService company)
    {
        _db = db;
        _files = files;
        _pdf = pdf;
        _company = company;
    }

    /// <summary>Rezervasyonda taslak üretir, teslimden sonra saklanan imzalı belgeyi verir.</summary>
    public async Task<byte[]> GetContractAsync(int rentalId)
    {
        var r = await LoadAsync(rentalId);
        if (await ReadAsync(r.ContractPath) is { } stored) return stored;

        var bytes = _pdf.GenerateContract(r, await _company.GetAsync(), await DamagesAtDeliveryAsync(r));
        if (r.Status is RentalStatus.Active or RentalStatus.Completed)
            await StoreAsync(r, "contract", bytes, path => r.ContractPath = path);
        return bytes;
    }

    /// <summary>Tamamlanmış kiralamanın iade belgesi.</summary>
    public async Task<byte[]?> GetReturnReportAsync(int rentalId)
    {
        var r = await LoadAsync(rentalId);
        if (r.Status != RentalStatus.Completed) return null;
        if (await ReadAsync(r.ReturnReportPath) is { } stored) return stored;

        var bytes = _pdf.GenerateReturnReport(r, await _company.GetAsync());
        await StoreAsync(r, "return", bytes, path => r.ReturnReportPath = path);
        return bytes;
    }

    /// <summary>Müşterinin imzaladığı anda araçta açık olan hasarlar ve bu teslimde eklenenler.</summary>
    private Task<List<DamageRecord>> DamagesAtDeliveryAsync(Rental r)
    {
        var at = r.SignedAt ?? DateTime.MaxValue;
        return _db.Damages.AsNoTracking()
            .Where(d => d.VehicleId == r.VehicleId &&
                        (d.RentalId == r.Id
                            ? d.DetectedAt == InspectionStage.Pickup
                            : d.CreatedAt <= at && (!d.IsRepaired || d.RepairedAt > at)))
            .OrderBy(d => d.Angle).ToListAsync();
    }

    private Task<Rental> LoadAsync(int id) => _db.Rentals
        .Include(r => r.Vehicle).Include(r => r.Customer).Include(r => r.Payments).Include(r => r.Photos)
        .Include(r => r.Damages).Include(r => r.Charges).Include(r => r.Extensions)
        .AsSplitQuery().FirstAsync(r => r.Id == id);

    private async Task<byte[]?> ReadAsync(string? path)
    {
        if (path is null) return null;
        await using var stream = _files.OpenRead(path);
        if (stream is null) return null;
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms);
        return ms.ToArray();
    }

    private async Task StoreAsync(Rental r, string name, byte[] bytes, Action<string> setPath)
    {
        setPath(await _files.SaveAsync($"rentals/{r.Id}", $"{name}-{Guid.NewGuid():N}.pdf", new MemoryStream(bytes)));
        await _db.SaveChangesAsync();
    }
}
