using Renta360.Core.Domain;
using Renta360.Contracts;

namespace Renta360.Core.Services;

public class DashboardSnapshot
{
    public int TotalVehicles { get; set; }
    public int AvailableVehicles { get; set; }
    public int RentedVehicles { get; set; }
    public int MaintenanceVehicles { get; set; }
    public int ActiveRentals { get; set; }
    public int CustomerCount { get; set; }
    public decimal MonthRevenue { get; set; }
    public decimal OutstandingBalance { get; set; }

    public List<Rental> TodayPickups { get; set; } = new();
    public List<Rental> TodayReturns { get; set; } = new();
    public List<Rental> OverdueRentals { get; set; } = new();
    public List<ExpiryAlert> ExpiryAlerts { get; set; } = new();
    public List<KabisReminderDto> KabisReminders { get; set; } = new();

    public int OccupancyPercent => TotalVehicles == 0 ? 0 : (int)Math.Round(100.0 * RentedVehicles / TotalVehicles);
}

public record ExpiryAlert(Vehicle Vehicle, string Kind, DateTime Date)
{
    public int DaysLeft => (Date.Date - DateTime.Today).Days;
}
