using Microsoft.EntityFrameworkCore;
using Renta360.Core.Domain;
using Renta360.Contracts;

namespace Renta360.Core.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Rental> Rentals => Set<Rental>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<MaintenanceRecord> MaintenanceRecords => Set<MaintenanceRecord>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Vehicle>(e =>
        {
            e.HasIndex(x => x.Plate).IsUnique();
            e.Property(x => x.DailyRate).HasPrecision(18, 2);
            e.Ignore(x => x.DisplayName);
        });

        b.Entity<Customer>(e =>
        {
            e.HasIndex(x => x.IdentityNumber);
            e.HasIndex(x => x.Phone);
            e.Ignore(x => x.FullName);
        });

        b.Entity<Rental>(e =>
        {
            e.HasIndex(x => x.ContractNumber).IsUnique();
            e.HasIndex(x => new { x.VehicleId, x.StartDate, x.EndDate });
            e.Property(x => x.DailyRate).HasPrecision(18, 2);
            e.Property(x => x.Discount).HasPrecision(18, 2);
            e.Property(x => x.ExtraCharges).HasPrecision(18, 2);
            e.Property(x => x.Deposit).HasPrecision(18, 2);
            e.Property(x => x.TotalAmount).HasPrecision(18, 2);
            e.Ignore(x => x.PaidAmount);
            e.Ignore(x => x.Balance);
            e.Ignore(x => x.DepositHeld);
            e.Ignore(x => x.IsOverdue);
            e.HasOne(x => x.Vehicle).WithMany(v => v.Rentals).HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Customer).WithMany(c => c.Rentals).HasForeignKey(x => x.CustomerId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Payment>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasOne(x => x.Rental).WithMany(r => r.Payments).HasForeignKey(x => x.RentalId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<MaintenanceRecord>(e =>
        {
            e.Property(x => x.Cost).HasPrecision(18, 2);
            e.HasOne(x => x.Vehicle).WithMany(v => v.MaintenanceRecords).HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.Cascade);
        });

        // SQLite decimal üzerinde sıralama/toplama yapamadığı için decimal'leri double olarak saklıyoruz.
        if (Database.ProviderName == "Microsoft.EntityFrameworkCore.Sqlite")
        {
            var converter = new Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<decimal, double>(
                v => (double)v, v => (decimal)v);
            foreach (var entity in b.Model.GetEntityTypes())
            foreach (var prop in entity.GetProperties().Where(p => p.ClrType == typeof(decimal)))
                prop.SetValueConverter(converter);
        }
    }
}
