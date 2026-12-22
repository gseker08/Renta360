using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage;

namespace Renta360.Core.Data;

/// <summary>Veritabanını oluşturur veya bekleyen migration'ları uygular.</summary>
public static class DatabaseInitializer
{
    public static void Migrate(AppDbContext db)
    {
        AdoptDatabaseCreatedWithoutMigrations(db);
        db.Database.Migrate();
    }

    /// <summary>
    /// Migration'dan önceki sürümler veritabanını EnsureCreated ile kuruyordu. Bu veritabanlarında tablolar var
    /// ama migration geçmişi yok; ilk migration'ı uygulanmış sayarak mevcut veriyi koruruz.
    /// </summary>
    private static void AdoptDatabaseCreatedWithoutMigrations(AppDbContext db)
    {
        var creator = db.GetService<IRelationalDatabaseCreator>();
        if (!creator.Exists() || !creator.HasTables()) return;

        var history = db.GetService<IHistoryRepository>();
        if (history.Exists()) return;

        var initial = db.Database.GetMigrations().First();
        db.Database.ExecuteSqlRaw(history.GetCreateIfNotExistsScript());
        db.Database.ExecuteSqlRaw(history.GetInsertScript(new HistoryRow(initial, ProductInfo.GetVersion())));
    }
}
