using Microsoft.EntityFrameworkCore;

namespace Renta360.Core.Data;

/// <summary>
/// SQL Server migration'larının ayrı tutulması için kullanılan context. Kolon tipleri SQLite'tan farklı
/// olduğu için iki sağlayıcının migration'ları ayrıdır; model aynıdır.
/// </summary>
public class SqlServerAppDbContext : AppDbContext
{
    public SqlServerAppDbContext(DbContextOptions<SqlServerAppDbContext> options) : base(options) { }
}
