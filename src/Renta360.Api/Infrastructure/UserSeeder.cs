using Microsoft.AspNetCore.Identity;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;

namespace Renta360.Api.Infrastructure;

public static class UserSeeder
{
    /// <summary>Hiç kullanıcı yoksa yapılandırmadaki ilk yöneticiyi oluşturur.</summary>
    public static void EnsureAdmin(AppDbContext db, IPasswordHasher<AppUser> hasher, IConfiguration config, bool isDevelopment)
    {
        if (db.Users.Any()) return;
        var email = config["InitialAdmin:Email"];
        var password = config["InitialAdmin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            if (!isDevelopment) return;
            email = "admin@renta360.local";
            password = "Renta360!";
        }
        var admin = new AppUser { FullName = config["InitialAdmin:FullName"] ?? "Yönetici", Email = email.Trim().ToLowerInvariant(), Role = UserRole.Admin };
        admin.PasswordHash = hasher.HashPassword(admin, password);
        db.Users.Add(admin);

        if (isDevelopment)
        {
            foreach (var (name, mail, role) in new[] { ("Ayşe Ofis", "ofis@renta360.local", UserRole.Office), ("Mert Saha", "saha@renta360.local", UserRole.Field) })
            {
                var u = new AppUser { FullName = name, Email = mail, Role = role };
                u.PasswordHash = hasher.HashPassword(u, "Renta360!");
                db.Users.Add(u);
            }
        }
        db.SaveChanges();
    }
}
