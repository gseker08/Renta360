using Microsoft.AspNetCore.Mvc;
using Renta360.Api.Infrastructure;
using Renta360.Contracts;
using Renta360.Core.Services;

namespace Renta360.Api.Controllers;

public class DashboardController : ApiControllerBase
{
    private readonly DashboardService _dashboard;

    public DashboardController(DashboardService dashboard) => _dashboard = dashboard;

    [HttpGet]
    public async Task<DashboardDto> Get([FromQuery] int alertDays = 30)
    {
        var vm = await _dashboard.BuildAsync(Math.Clamp(alertDays, 1, 365));
        return new DashboardDto(
            vm.TotalVehicles, vm.AvailableVehicles, vm.RentedVehicles, vm.MaintenanceVehicles,
            vm.ActiveRentals, vm.OccupancyPercent, vm.MonthRevenue, vm.OutstandingBalance,
            vm.TodayPickups.Select(r => r.ToSummary()).ToList(),
            vm.TodayReturns.Select(r => r.ToSummary()).ToList(),
            vm.OverdueRentals.Select(r => r.ToSummary()).ToList(),
            vm.ExpiryAlerts.Select(a => new ExpiryAlertDto(a.Vehicle.Id, a.Vehicle.Plate,
                $"{a.Vehicle.Brand} {a.Vehicle.Model}", a.Kind, a.Date, a.DaysLeft)).ToList());
    }
}
