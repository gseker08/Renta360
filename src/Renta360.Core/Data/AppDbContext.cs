using Microsoft.EntityFrameworkCore;
using Renta360.Core.Domain;
using Renta360.Contracts;

namespace Renta360.Core.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    /// <summary>Sağlayıcıya özel alt context'ler için (bkz. <see cref="SqlServerAppDbContext"/>).</summary>
    protected AppDbContext(DbContextOptions options) : base(options) { }

    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Rental> Rentals => Set<Rental>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<MaintenanceRecord> MaintenanceRecords => Set<MaintenanceRecord>();
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<RentalPhoto> RentalPhotos => Set<RentalPhoto>();
    public DbSet<DamageRecord> Damages => Set<DamageRecord>();
    public DbSet<RentalCharge> RentalCharges => Set<RentalCharge>();
    public DbSet<RentalExtension> RentalExtensions => Set<RentalExtension>();
    public DbSet<RentalDocument> RentalDocuments => Set<RentalDocument>();
    public DbSet<CompanySettings> CompanySettings => Set<CompanySettings>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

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

        b.Entity<AppUser>(e => e.HasIndex(x => x.Email).IsUnique());

        b.Entity<RentalPhoto>(e =>
        {
            e.HasIndex(x => new { x.RentalId, x.Stage, x.Angle });
            e.HasOne(x => x.Rental).WithMany(r => r.Photos).HasForeignKey(x => x.RentalId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<DamageRecord>(e =>
        {
            e.HasOne(x => x.Vehicle).WithMany(v => v.Damages).HasForeignKey(x => x.VehicleId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Rental).WithMany(r => r.Damages).HasForeignKey(x => x.RentalId).OnDelete(DeleteBehavior.SetNull);
        });

        b.Entity<RentalCharge>(e =>
        {
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasOne(x => x.Rental).WithMany(r => r.Charges).HasForeignKey(x => x.RentalId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<RentalExtension>(e =>
        {
            e.Property(x => x.AddedAmount).HasPrecision(18, 2);
            e.HasOne(x => x.Rental).WithMany(r => r.Extensions).HasForeignKey(x => x.RentalId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<RentalDocument>(e =>
        {
            e.HasIndex(x => new { x.RentalId, x.Type }).IsUnique();
            e.HasOne(x => x.Rental).WithMany(r => r.Documents).HasForeignKey(x => x.RentalId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CompanySettings>(e => e.Property(x => x.Id).ValueGeneratedNever());

        b.Entity<RefreshToken>(e =>
        {
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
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
