using Microsoft.EntityFrameworkCore;
using Renta360.Core.Data;
using Renta360.Core.Domain;
using Renta360.Contracts;

namespace Renta360.Core.Services;

public class DashboardService
{
    private readonly AppDbContext _db;
    private readonly TimeProvider _time;

    public DashboardService(AppDbContext db, TimeProvider time)
    {
        _db = db;
        _time = time;
    }

    public async Task<DashboardViewModel> BuildAsync(int alertDays = 30)
    {
        var now = _time.GetLocalNow().DateTime;
        var today = now.Date;
        var tomorrow = today.AddDays(1);
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var alertLimit = today.AddDays(alertDays);

        var vm = new DashboardViewModel
        {
            TotalVehicles = await _db.Vehicles.CountAsync(),
            AvailableVehicles = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Available),
            RentedVehicles = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Rented),
            MaintenanceVehicles = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Maintenance),
            ActiveRentals = await _db.Rentals.CountAsync(r => r.Status == RentalStatus.Active),
            CustomerCount = await _db.Customers.CountAsync(),
            MonthRevenue = await _db.Payments
                .Where(p => p.Date >= monthStart && (p.Type == PaymentType.Rental || p.Type == PaymentType.ExtraCharge))
                .SumAsync(p => p.Amount),
        };

        var openRentals = await _db.Rentals
            .Include(r => r.Vehicle).Include(r => r.Customer).Include(r => r.Payments)
            .Where(r => r.Status == RentalStatus.Reserved || r.Status == RentalStatus.Active)
            .ToListAsync();

        vm.TodayPickups = openRentals.Where(r => r.Status == RentalStatus.Reserved && r.StartDate < tomorrow)
            .OrderBy(r => r.StartDate).ToList();
        vm.TodayReturns = openRentals.Where(r => r.Status == RentalStatus.Active && r.EndDate >= now && r.EndDate < tomorrow)
            .OrderBy(r => r.EndDate).ToList();
        vm.OverdueRentals = openRentals.Where(r => r.Status == RentalStatus.Active && r.EndDate < now)
            .OrderBy(r => r.EndDate).ToList();
        vm.OutstandingBalance = await _db.Rentals
            .Where(r => r.Status == RentalStatus.Active || r.Status == RentalStatus.Completed)
            .Select(r => r.TotalAmount - r.Payments
                .Where(p => p.Type == PaymentType.Rental || p.Type == PaymentType.ExtraCharge)
                .Sum(p => p.Amount))
            .Where(balance => balance > 0)
            .SumAsync();

        var vehicles = await _db.Vehicles
            .Where(v => v.InsuranceExpiry <= alertLimit || v.CascoExpiry <= alertLimit || v.InspectionExpiry <= alertLimit)
            .ToListAsync();
        foreach (var v in vehicles)
        {
            if (v.InsuranceExpiry <= alertLimit) vm.ExpiryAlerts.Add(new ExpiryAlert(v, "Trafik Sigortası", v.InsuranceExpiry!.Value));
            if (v.CascoExpiry <= alertLimit) vm.ExpiryAlerts.Add(new ExpiryAlert(v, "Kasko", v.CascoExpiry!.Value));
            if (v.InspectionExpiry <= alertLimit) vm.ExpiryAlerts.Add(new ExpiryAlert(v, "Muayene", v.InspectionExpiry!.Value));
        }
        vm.ExpiryAlerts = vm.ExpiryAlerts.OrderBy(a => a.Date).ToList();
        return vm;
    }
}
