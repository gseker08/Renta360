using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Renta360.Api.Infrastructure;
using Renta360.Contracts;

namespace Renta360.Api.Controllers;

/// <summary>Sözleşmede yazan işletme bilgileri, sözleşme şartları ve uyarı ayarları.</summary>
public class SettingsController : ApiControllerBase
{
    private readonly CompanySettingsService _settings;

    public SettingsController(CompanySettingsService settings) => _settings = settings;

    [HttpGet("company")]
    public async Task<CompanySettingsDto> Get()
    {
        var s = await _settings.GetAsync();
        return new CompanySettingsDto
        {
            Name = s.Name, Address = s.Address, Phone = s.Phone, TaxOffice = s.TaxOffice, TaxNumber = s.TaxNumber,
            Terms = CompanySettingsService.SplitTerms(s), AlertDays = s.AlertDays, RequireDocumentPhotos = s.RequireDocumentPhotos,
        };
    }

    [HttpPut("company"), Authorize(Roles = Roles.Admin)]
    public async Task<ActionResult<CompanySettingsDto>> Update(CompanySettingsDto request)
    {
        var result = await _settings.SaveAsync(request);
        return result.Succeeded ? await Get() : Problem(result);
    }
}
