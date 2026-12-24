using Renta360.Contracts;

namespace Renta360.Core.Domain;

public class AppUser
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public UserRole Role { get; set; } = UserRole.Office;
    public bool IsActive { get; set; } = true;

    /// <summary>Token'lara yazılır. Artırıldığında kullanıcının açık oturumları geçersiz olur.</summary>
    public int TokenVersion { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
