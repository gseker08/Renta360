using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Renta360.Api.Infrastructure;
using Renta360.Core.Data;
using Renta360.Core.Services;

namespace Renta360.Api.Controllers;

/// <summary>İmzalı, süreli bağlantı ile fotoğraf ve imza indirme.</summary>
[AllowAnonymous]
public class FilesController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly IFileStorage _files;
    private readonly FileUrlSigner _signer;

    public FilesController(AppDbContext db, IFileStorage files, FileUrlSigner signer)
    {
        _db = db;
        _files = files;
        _signer = signer;
    }

    [HttpGet("photos/{id:int}")]
    public async Task<IActionResult> Photo(int id, [FromQuery] long exp, [FromQuery] string? sig)
    {
        if (!_signer.Validate("photo", id, exp, sig)) return Unauthorized();
        var photo = await _db.RentalPhotos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        var stream = photo is null ? null : _files.OpenRead(photo.FilePath);
        if (stream is null) return NotFound();
        Response.Headers.CacheControl = "private, max-age=43200";
        return File(stream, photo!.ContentType);
    }

    [HttpGet("documents/{id:int}")]
    public async Task<IActionResult> Document(int id, [FromQuery] long exp, [FromQuery] string? sig)
    {
        if (!_signer.Validate("document", id, exp, sig)) return Unauthorized();
        var document = await _db.RentalDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == id);
        var stream = document is null ? null : _files.OpenRead(document.FilePath);
        if (stream is null) return NotFound();
        Response.Headers.CacheControl = "no-store";
        return File(stream, document!.ContentType);
    }

    [HttpGet("signatures/{rentalId:int}")]
    public async Task<IActionResult> Signature(int rentalId, [FromQuery] long exp, [FromQuery] string? sig)
    {
        if (!_signer.Validate("signature", rentalId, exp, sig)) return Unauthorized();
        var path = await _db.Rentals.Where(r => r.Id == rentalId).Select(r => r.SignaturePath).FirstOrDefaultAsync();
        var stream = path is null ? null : _files.OpenRead(path);
        return stream is null ? NotFound() : File(stream, "image/png");
    }
}
