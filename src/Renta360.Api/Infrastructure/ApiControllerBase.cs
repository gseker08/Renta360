using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Renta360.Contracts;
using Renta360.Core.Services;

namespace Renta360.Api.Infrastructure;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public abstract class ApiControllerBase : ControllerBase
{
    protected int? CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;

    protected ActionResult Problem(OperationResult result) =>
        BadRequest(new ApiError(result.Errors.FirstOrDefault() ?? "İşlem başarısız.", result.Errors));

    protected ActionResult Problem(string message) => BadRequest(new ApiError(message, new[] { message }));
}

public static class Roles
{
    public const string Admin = nameof(UserRole.Admin);
    public const string AdminOrOffice = nameof(UserRole.Admin) + "," + nameof(UserRole.Office);
}
