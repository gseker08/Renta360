using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Renta360.Api.Infrastructure;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;

namespace Renta360.Api.Controllers;

/// <summary>Kullanıcı ve rol yönetimi. Kullanıcı silinmez, pasife alınır; böylece çektiği fotoğrafların kaydı korunur.</summary>
[Authorize(Roles = Roles.Admin)]
public class UsersController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserService _users;

    public UsersController(AppDbContext db, UserService users)
    {
        _db = db;
        _users = users;
    }

    [HttpGet]
    public async Task<List<UserListItemDto>> List()
    {
        var list = await _db.Users.AsNoTracking().OrderByDescending(u => u.IsActive).ThenBy(u => u.FullName).ToListAsync();
        return list.Select(ToDto).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserListItemDto>> Get(int id)
    {
        var user = await _db.Users.FindAsync(id);
        return user is null ? NotFound() : ToDto(user);
    }

    [HttpPost]
    public async Task<ActionResult<UserListItemDto>> Create(CreateUserRequest request)
    {
        var (result, user) = await _users.CreateAsync(request);
        return result.Succeeded ? CreatedAtAction(nameof(Get), new { id = user!.Id }, ToDto(user)) : Problem(result);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserListItemDto>> Update(int id, UpdateUserRequest request)
    {
        var user = await _db.Users.FindAsync(id);
        if (user is null) return NotFound();
        var result = await _users.UpdateAsync(user, request, CurrentUserId);
        return result.Succeeded ? ToDto(user) : Problem(result);
    }

    /// <summary>Şifresini unutan kullanıcıya yeni şifre atar ve açık oturumlarını kapatır.</summary>
    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, ResetPasswordRequest request)
    {
        var user = await _db.Users.FindAsync(id);
        if (user is null) return NotFound();
        var result = await _users.ResetPasswordAsync(user, request.NewPassword);
        return result.Succeeded ? NoContent() : Problem(result);
    }

    private static UserListItemDto ToDto(AppUser u) => new(u.Id, u.FullName, u.Email, u.Role, u.IsActive, u.CreatedAt);
}
