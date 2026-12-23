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

    public async Task<DashboardSnapshot> BuildAsync(int alertDays = 30)
    {
        var now = _time.GetLocalNow().DateTime;
        var today = now.Date;
        var tomorrow = today.AddDays(1);
        var monthStart = new DateTime(today.Year, today.Month, 1);
        var alertLimit = today.AddDays(alertDays);

        var vm = new DashboardSnapshot
        {
            TotalVehicles = await _db.Vehicles.CountAsync(),
            AvailableVehicles = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Available),
            RentedVehicles = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Rented),
            MaintenanceVehicles = await _db.Vehicles.CountAsync(v => v.Status == VehicleStatus.Maintenance),
            ActiveRentals = await _db.Rentals.CountAsync(r => r.Status == RentalStatus.Active),
            CustomerCount = await _db.Customers.CountAsync(),
            MonthRevenue = await _db.Payments
                .Where(p => p.VoidedAt == null && p.Date >= monthStart &&
                            (p.Type == PaymentType.Rental || p.Type == PaymentType.ExtraCharge || p.Type == PaymentType.RentalRefund))
                .SumAsync(p => p.Type == PaymentType.RentalRefund ? -p.Amount : p.Amount),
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
                .Where(p => p.VoidedAt == null &&
                            (p.Type == PaymentType.Rental || p.Type == PaymentType.ExtraCharge || p.Type == PaymentType.RentalRefund))
                .Sum(p => p.Type == PaymentType.RentalRefund ? -p.Amount : p.Amount))
            .Where(balance => balance > 0)
            .SumAsync();

        var unreported = await _db.Rentals.Include(r => r.Vehicle).Include(r => r.Customer)
            .Where(r => ((r.Status == RentalStatus.Active || r.Status == RentalStatus.Completed) && !r.KabisPickupReported) ||
                        (r.Status == RentalStatus.Completed && !r.KabisReturnReported))
            .ToListAsync();
        vm.KabisReminders = unreported.SelectMany(KabisReminders).OrderBy(k => k.EventDate).ToList();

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

    private static IEnumerable<KabisReminderDto> KabisReminders(Rental r)
    {
        if (!r.KabisPickupReported)
            yield return new KabisReminderDto(r.Id, r.Vehicle!.Plate, r.Customer!.FullName, InspectionStage.Pickup, r.StartDate);
        if (r.Status == RentalStatus.Completed && !r.KabisReturnReported)
            yield return new KabisReminderDto(r.Id, r.Vehicle!.Plate, r.Customer!.FullName, InspectionStage.Return, r.ActualReturnDate ?? r.EndDate);
    }
}
