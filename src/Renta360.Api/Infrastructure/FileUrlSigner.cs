using System.Security.Cryptography;
using System.Text;

namespace Renta360.Api.Infrastructure;

/// <summary>
/// Fotoğraflar için süreli, imzalı URL üretir. Mobil uygulamadaki Image kontrolü
/// Authorization başlığı gönderemediği için fotoğraflar bu imzalı adresten indirilir.
/// </summary>
public class FileUrlSigner
{
    private readonly byte[] _key;
    private readonly TimeProvider _time;
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);
    private static readonly TimeSpan DocumentLifetime = TimeSpan.FromMinutes(10);

    public FileUrlSigner(byte[] key, TimeProvider time)
    {
        _key = key;
        _time = time;
    }

    public string PhotoUrl(int photoId)
    {
        var exp = _time.GetUtcNow().Add(Lifetime).ToUnixTimeSeconds();
        return $"/api/files/photos/{photoId}?exp={exp}&sig={Sign($"photo:{photoId}:{exp}")}";
    }

    /// <summary>Kimlik ve ehliyet fotoğrafı: bağlantı kısa sürede kapanır.</summary>
    public string DocumentUrl(int documentId)
    {
        var exp = _time.GetUtcNow().Add(DocumentLifetime).ToUnixTimeSeconds();
        return $"/api/files/documents/{documentId}?exp={exp}&sig={Sign($"document:{documentId}:{exp}")}";
    }

    public string SignatureUrl(int rentalId)
    {
        var exp = _time.GetUtcNow().Add(Lifetime).ToUnixTimeSeconds();
        return $"/api/files/signatures/{rentalId}?exp={exp}&sig={Sign($"signature:{rentalId}:{exp}")}";
    }

    public bool Validate(string kind, int id, long exp, string? sig)
    {
        if (string.IsNullOrEmpty(sig) || exp < _time.GetUtcNow().ToUnixTimeSeconds()) return false;
        var expected = Encoding.ASCII.GetBytes(Sign($"{kind}:{id}:{exp}"));
        var actual = Encoding.ASCII.GetBytes(sig);
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }

    private string Sign(string payload)
    {
        using var hmac = new HMACSHA256(_key);
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(payload))).ToLowerInvariant();
    }
}
