using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;

namespace Renta360.Api.Infrastructure;

/// <summary>Oturum açar ve yeniler. Yenileme anahtarı tek kullanımlıktır, her yenilemede değişir.</summary>
public class SessionService
{
    private readonly AppDbContext _db;
    private readonly TokenService _tokens;
    private readonly JwtOptions _options;
    private readonly TimeProvider _time;

    public SessionService(AppDbContext db, TokenService tokens, JwtOptions options, TimeProvider time)
    {
        _db = db;
        _tokens = tokens;
        _options = options;
        _time = time;
    }

    public async Task<LoginResponse> StartAsync(AppUser user)
    {
        var now = _time.GetUtcNow().UtcDateTime;
        await _db.RefreshTokens
            .Where(t => t.UserId == user.Id && (t.ExpiresAtUtc <= now || t.TokenVersion != user.TokenVersion)).ExecuteDeleteAsync();

        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var expires = now.AddDays(_options.RefreshDays);
        _db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = Hash(secret), TokenVersion = user.TokenVersion, ExpiresAtUtc = expires });
        await _db.SaveChangesAsync();
        return _tokens.Create(user) with { RefreshToken = secret, RefreshExpiresAt = expires };
    }

    /// <summary>Anahtar geçersiz, süresi dolmuş veya daha önce kullanılmışsa null döner.</summary>
    public async Task<LoginResponse?> RefreshAsync(string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret)) return null;
        var hash = Hash(secret);
        var token = await _db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash);
        // Silme aynı zamanda kilittir: anahtarı aynı anda kullanan iki istekten yalnızca biri devam eder.
        if (token is null || await _db.RefreshTokens.Where(t => t.Id == token.Id).ExecuteDeleteAsync() == 0) return null;
        if (token.ExpiresAtUtc <= _time.GetUtcNow().UtcDateTime) return null;
        var user = await _db.Users.FindAsync(token.UserId);
        return user is { IsActive: true } && user.TokenVersion == token.TokenVersion ? await StartAsync(user) : null;
    }

    public async Task EndAsync(string? secret)
    {
        if (string.IsNullOrWhiteSpace(secret)) return;
        var hash = Hash(secret);
        await _db.RefreshTokens.Where(t => t.TokenHash == hash).ExecuteDeleteAsync();
    }

    private static string Hash(string secret) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(secret)));
}
