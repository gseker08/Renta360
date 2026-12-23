using Microsoft.EntityFrameworkCore;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;
using Renta360.Core.Services;

namespace Renta360.Api.Infrastructure;

/// <summary>İşletme ayarları. Yönetici henüz kaydetmediyse yapılandırmadaki <see cref="CompanyOptions"/> geçerlidir.</summary>
public class CompanySettingsService
{
    private readonly AppDbContext _db;
    private readonly CompanyOptions _defaults;

    public CompanySettingsService(AppDbContext db, CompanyOptions defaults)
    {
        _db = db;
        _defaults = defaults;
    }

    public async Task<CompanySettings> GetAsync() =>
        await _db.CompanySettings.AsNoTracking().FirstOrDefaultAsync() ?? new CompanySettings
        {
            Name = _defaults.Name,
            Address = _defaults.Address,
            Phone = _defaults.Phone,
            TaxOffice = _defaults.TaxOffice,
            TaxNumber = _defaults.TaxNumber,
            Terms = string.Join('\n', _defaults.Terms),
        };

    public async Task<OperationResult> SaveAsync(CompanySettingsDto request)
    {
        var settings = await _db.CompanySettings.FirstOrDefaultAsync();
        var isNew = settings is null;
        settings ??= new CompanySettings();
        settings.Name = (request.Name ?? "").Trim();
        settings.Address = Clean(request.Address);
        settings.Phone = Clean(request.Phone);
        settings.TaxOffice = Clean(request.TaxOffice);
        settings.TaxNumber = Clean(request.TaxNumber);
        // Madde içindeki satır sonu yeni madde sayılmasın.
        settings.Terms = string.Join('\n', (request.Terms ?? new()).Select(t => string.Join(' ', (t ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)))
            .Where(t => t.Length > 0));
        settings.AlertDays = request.AlertDays;
        settings.RequireDocumentPhotos = request.RequireDocumentPhotos;

        var errors = EntityValidator.Validate(settings);
        if (settings.Terms.Length == 0) errors.Add("En az bir sözleşme şartı girin.");
        if (errors.Count > 0) return OperationResult.Fail(errors.ToArray());
        if (isNew) _db.CompanySettings.Add(settings);
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    public static List<string> SplitTerms(CompanySettings settings) =>
        settings.Terms.Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
}
