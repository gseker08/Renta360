using Microsoft.AspNetCore.Mvc;
using Renta360.Api.Infrastructure;
using Renta360.Contracts;
using Renta360.Core.Services;

namespace Renta360.Api.Controllers;

public class DashboardController : ApiControllerBase
{
    private readonly DashboardService _dashboard;
    private readonly CompanySettingsService _settings;

    public DashboardController(DashboardService dashboard, CompanySettingsService settings)
    {
        _dashboard = dashboard;
        _settings = settings;
    }

    /// <param name="alertDays">Verilmezse işletme ayarındaki gün sayısı kullanılır.</param>
    [HttpGet]
    public async Task<DashboardDto> Get([FromQuery] int? alertDays = null)
    {
        var vm = await _dashboard.BuildAsync(Math.Clamp(alertDays ?? (await _settings.GetAsync()).AlertDays, 1, 365));
        return new DashboardDto(
            vm.TotalVehicles, vm.AvailableVehicles, vm.RentedVehicles, vm.MaintenanceVehicles,
            vm.ActiveRentals, vm.OccupancyPercent, vm.MonthRevenue, vm.OutstandingBalance,
            vm.TodayPickups.Select(r => r.ToSummary()).ToList(),
            vm.TodayReturns.Select(r => r.ToSummary()).ToList(),
            vm.OverdueRentals.Select(r => r.ToSummary()).ToList(),
            vm.ExpiryAlerts.Select(a => new ExpiryAlertDto(a.Vehicle.Id, a.Vehicle.Plate,
                $"{a.Vehicle.Brand} {a.Vehicle.Model}", a.Kind, a.Date, a.DaysLeft)).ToList(),
            vm.KabisReminders);
    }
}
