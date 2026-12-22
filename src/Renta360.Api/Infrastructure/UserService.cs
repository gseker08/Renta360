using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;
using Renta360.Core.Services;

namespace Renta360.Api.Infrastructure;

/// <summary>Kullanıcı ekleme, rol/durum değiştirme ve şifre işlemleri.</summary>
public class UserService
{
    public const int MinPasswordLength = 8;

    private readonly AppDbContext _db;
    private readonly IPasswordHasher<AppUser> _hasher;

    public UserService(AppDbContext db, IPasswordHasher<AppUser> hasher)
    {
        _db = db;
        _hasher = hasher;
    }

    public async Task<bool> IsSessionValidAsync(ClaimsPrincipal principal)
    {
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ||
            !int.TryParse(principal.FindFirstValue(TokenService.TokenVersionClaim), out var version)) return false;
        return await _db.Users.AnyAsync(u => u.Id == id && u.IsActive && u.TokenVersion == version);
    }

    public async Task<(OperationResult Result, AppUser? User)> CreateAsync(CreateUserRequest request)
    {
        var user = new AppUser { FullName = Clean(request.FullName), Email = NormalizeEmail(request.Email), Role = request.Role };
        var errors = await ValidateAsync(user);
        errors.AddRange(ValidatePassword(request.Password));
        if (errors.Count > 0) return (OperationResult.Fail(errors.ToArray()), null);

        user.PasswordHash = _hasher.HashPassword(user, request.Password);
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
        return (OperationResult.Ok(), user);
    }

    public async Task<OperationResult> UpdateAsync(AppUser user, UpdateUserRequest request, int? currentUserId)
    {
        var losesAdmin = user.Role == UserRole.Admin && user.IsActive && (request.Role != UserRole.Admin || !request.IsActive);
        if (losesAdmin && user.Id == currentUserId)
            return OperationResult.Fail("Kendi yönetici yetkinizi kaldıramaz veya hesabınızı pasife alamazsınız.");
        if (losesAdmin && !await _db.Users.AnyAsync(u => u.Id != user.Id && u.Role == UserRole.Admin && u.IsActive))
            return OperationResult.Fail("En az bir aktif yönetici kalmalıdır.");

        var accessChanged = user.Role != request.Role || user.IsActive != request.IsActive;
        user.FullName = Clean(request.FullName);
        user.Email = NormalizeEmail(request.Email);
        user.Role = request.Role;
        user.IsActive = request.IsActive;
        var errors = await ValidateAsync(user);
        if (errors.Count > 0) return OperationResult.Fail(errors.ToArray());

        if (accessChanged) user.TokenVersion++;
        await _db.SaveChangesAsync();
        return OperationResult.Ok();
    }

    public async Task<OperationResult> ResetPasswordAsync(AppUser user, string newPassword)
    {
        var errors = ValidatePassword(newPassword);
        if (errors.Count > 0) return OperationResult.Fail(errors.ToArray());
        await SetPasswordAsync(user, newPassword);
        return OperationResult.Ok();
    }

    public async Task<(OperationResult Result, AppUser? User)> ChangePasswordAsync(int userId, ChangePasswordRequest request)
    {
        var user = await _db.Users.FindAsync(userId);
        if (user is null) return (OperationResult.Fail("Kullanıcı bulunamadı."), null);
        if (_hasher.VerifyHashedPassword(user, user.PasswordHash, request.CurrentPassword ?? "") == PasswordVerificationResult.Failed)
            return (OperationResult.Fail("Mevcut şifre hatalı."), null);
        var errors = ValidatePassword(request.NewPassword);
        if (errors.Count > 0) return (OperationResult.Fail(errors.ToArray()), null);
        await SetPasswordAsync(user, request.NewPassword);
        return (OperationResult.Ok(), user);
    }

    private async Task SetPasswordAsync(AppUser user, string password)
    {
        user.PasswordHash = _hasher.HashPassword(user, password);
        user.TokenVersion++;
        await _db.SaveChangesAsync();
    }

    private async Task<List<string>> ValidateAsync(AppUser user)
    {
        var errors = new List<string>();
        if (user.FullName.Length is 0 or > 100) errors.Add("Ad soyad zorunludur (en fazla 100 karakter).");
        if (user.Email.Length > 100 || !new EmailAddressAttribute().IsValid(user.Email) || user.Email.Length == 0)
            errors.Add("Geçerli bir e-posta girin.");
        if (!Enum.IsDefined(user.Role)) errors.Add("Geçerli bir rol seçin.");
        if (await _db.Users.AnyAsync(u => u.Email == user.Email && u.Id != user.Id))
            errors.Add("Bu e-posta ile kayıtlı bir kullanıcı var.");
        return errors;
    }

    private static List<string> ValidatePassword(string? password) =>
        string.IsNullOrWhiteSpace(password) || password.Length < MinPasswordLength
            ? new() { $"Şifre en az {MinPasswordLength} karakter olmalıdır." }
            : new();

    private static string Clean(string? value) => (value ?? "").Trim();
    private static string NormalizeEmail(string? value) => Clean(value).ToLowerInvariant();
}
