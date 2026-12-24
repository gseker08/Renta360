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
}
