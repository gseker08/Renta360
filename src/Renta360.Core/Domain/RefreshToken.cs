namespace Renta360.Core.Domain;

/// <summary>Oturum yenileme anahtarı. Anahtarın kendisi değil özeti saklanır, her kullanımda yenisiyle değişir.</summary>
public class RefreshToken
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public AppUser? User { get; set; }
    public string TokenHash { get; set; } = "";

    /// <summary>Şifre veya rol değişince kullanıcınınki artar ve bu anahtar geçersiz kalır.</summary>
    public int TokenVersion { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
}
