using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Renta360.Core.Data;

namespace Renta360.Tests;

public class MigrationTests
{
    [Fact]
    public void Migrations_are_up_to_date_with_the_model_for_both_providers()
    {
        using var sqlite = new SqliteDesignTimeFactory().CreateDbContext([]);
        using var sqlServer = new SqlServerDesignTimeFactory().CreateDbContext([]);
        Assert.False(sqlite.Database.HasPendingModelChanges());
        Assert.False(sqlServer.Database.HasPendingModelChanges());
    }

    [Fact]
    public void Database_created_before_migrations_is_upgraded_without_losing_data()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options;

        // EnsureCreated ile kurulmuş eski veritabanı: ilk şema var, migration geçmişi yok.
        using (var old = new AppDbContext(options))
        {
            old.GetService<IMigrator>().Migrate(old.Database.GetMigrations().First());
            old.Database.ExecuteSqlRaw("DROP TABLE \"__EFMigrationsHistory\"");
            old.Database.ExecuteSqlRaw(
                "INSERT INTO Users (FullName, Email, PasswordHash, Role, IsActive, CreatedAt) VALUES ('Eski', 'eski@test.local', 'x', 1, 1, '2026-12-07')");
        }

        using var db = new AppDbContext(options);
        DatabaseInitializer.Migrate(db);
        Assert.Equal("eski@test.local", db.Users.Single().Email);
        Assert.Empty(db.Database.GetPendingMigrations());

        DatabaseInitializer.Migrate(db); // ikinci açılış sorunsuz olmalı
    }

    [Fact]
    public void Existing_extra_charges_become_a_charge_item()
    {
        using var conn = new SqliteConnection("DataSource=:memory:");
        conn.Open();
        using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(conn).Options);
        var before = db.Database.GetMigrations().Single(m => m.EndsWith("_AddUserTokenVersion"));
        db.GetService<IMigrator>().Migrate(before);
        db.Database.ExecuteSqlRaw("""
            INSERT INTO Vehicles (Id, Plate, Brand, Model, Year, Category, FuelType, Transmission, Mileage, DailyRate, Status, CreatedAt)
            VALUES (1, '34 A 1', 'x', 'y', 2024, 1, 1, 1, 0, 1000, 1, '2026-12-07');
            INSERT INTO Customers (Id, Type, FirstName, LastName, Phone, IsBlacklisted, CreatedAt) VALUES (1, 1, 'A', 'B', '1', 0, '2026-12-07');
            INSERT INTO Rentals (Id, ContractNumber, VehicleId, CustomerId, Status, StartDate, EndDate, DailyRate, Days, Discount, ExtraCharges, Deposit, TotalAmount, KabisPickupReported, KabisReturnReported, CreatedAt)
            VALUES (1, 'R1', 1, 1, 3, '2026-12-01', '2026-12-02', 1000, 1, 0, 350, 0, 1350, 1, 1, '2026-12-01'),
                   (2, 'R2', 1, 1, 3, '2026-12-03', '2026-12-04', 1000, 1, 0, 0, 0, 1000, 1, 1, '2026-12-03');
            """);

        db.Database.Migrate();
        var charge = Assert.Single(db.RentalCharges);
        Assert.Equal(1, charge.RentalId);
        Assert.Equal(350, charge.Amount);
    }
}
