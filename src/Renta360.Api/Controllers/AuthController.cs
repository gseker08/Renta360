using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Renta360.Api.Infrastructure;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;

namespace Renta360.Api.Controllers;

public class AuthController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly SessionService _sessions;
    private readonly IPasswordHasher<AppUser> _hasher;
    private readonly UserService _users;

    public AuthController(AppDbContext db, SessionService sessions, IPasswordHasher<AppUser> hasher, UserService users)
    {
        _db = db;
        _sessions = sessions;
        _hasher = hasher;
        _users = users;
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request)
    {
        var email = (request.Email ?? "").Trim().ToLowerInvariant();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email && u.IsActive);
        if (user is null || _hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password ?? "") == PasswordVerificationResult.Failed)
            return Unauthorized(new ApiError("E-posta veya şifre hatalı.", new[] { "E-posta veya şifre hatalı." }));
        return await _sessions.StartAsync(user);
    }

    /// <summary>Süresi dolan oturumu şifre sormadan yeniler. Yenileme anahtarı da değişir.</summary>
    [AllowAnonymous]
    [HttpPost("refresh")]
    public async Task<ActionResult<LoginResponse>> Refresh(RefreshRequest request) =>
        await _sessions.RefreshAsync(request.RefreshToken) is { } login
            ? login
            : Unauthorized(new ApiError("Oturumunuzun süresi doldu.", new[] { "Oturumunuzun süresi doldu." }));

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshRequest request)
    {
        await _sessions.EndAsync(request.RefreshToken);
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me()
    {
        var user = await _db.Users.FindAsync(CurrentUserId);
        return user is null ? NotFound() : new UserDto(user.Id, user.FullName, user.Email, user.Role);
    }

    /// <summary>Kullanıcının kendi şifresini değiştirmesi. Diğer cihazlardaki oturumlar kapanır, bu cihaz için yeni token döner.</summary>
    [HttpPost("change-password")]
    public async Task<ActionResult<LoginResponse>> ChangePassword(ChangePasswordRequest request)
    {
        var (result, user) = await _users.ChangePasswordAsync(CurrentUserId ?? 0, request);
        return result.Succeeded ? await _sessions.StartAsync(user!) : Problem(result);
    }
}
