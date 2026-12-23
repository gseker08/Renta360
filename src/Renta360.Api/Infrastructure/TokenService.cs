using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using Renta360.Contracts;
using Renta360.Core.Domain;

namespace Renta360.Api.Infrastructure;

public class JwtOptions
{
    public string Issuer { get; set; } = "Renta360";
    public string Audience { get; set; } = "Renta360.Mobile";
    /// <summary>En az 32 karakter. Üretimde ortam değişkeni veya secret store'dan verilmelidir.</summary>
    public string SigningKey { get; set; } = "";
    public int ExpiresHours { get; set; } = 12;
    /// <summary>Uygulama bu kadar gün hiç kullanılmazsa yeniden şifre istenir.</summary>
    public int RefreshDays { get; set; } = 30;
}

public class TokenService
{
    public const string TokenVersionClaim = "tv";

    private readonly JwtOptions _options;
    private readonly TimeProvider _time;

    public TokenService(JwtOptions options, TimeProvider time)
    {
        _options = options;
        _time = time;
    }

    public LoginResponse Create(AppUser user)
    {
        var expires = _time.GetUtcNow().AddHours(_options.ExpiresHours).UtcDateTime;
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.FullName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim(ClaimTypes.Role, user.Role.ToString()),
            new Claim(TokenVersionClaim, user.TokenVersion.ToString()),
        };
        var creds = new SigningCredentials(new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(_options.SigningKey)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(_options.Issuer, _options.Audience, claims,
            notBefore: _time.GetUtcNow().UtcDateTime, expires: expires, signingCredentials: creds);
        return new LoginResponse(new JwtSecurityTokenHandler().WriteToken(token), expires,
            new UserDto(user.Id, user.FullName, user.Email, user.Role));
    }
}
