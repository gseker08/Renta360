using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Renta360.Api.Infrastructure;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;

namespace Renta360.Api.Controllers;

public class VehiclesController : ApiControllerBase
{
    private readonly AppDbContext _db;
    private readonly FileUrlSigner _signer;
    private readonly TimeProvider _time;

    public VehiclesController(AppDbContext db, FileUrlSigner signer, TimeProvider time)
    {
        _db = db;
        _signer = signer;
        _time = time;
    }

    [HttpGet]
    public async Task<List<VehicleDto>> List([FromQuery] string? q, [FromQuery] VehicleStatus? status, [FromQuery] VehicleCategory? category)
    {
        var query = _db.Vehicles.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(v => v.Plate.Contains(term) || v.Brand.Contains(term) || v.Model.Contains(term));
        }
        if (status.HasValue) query = query.Where(v => v.Status == status);
        if (category.HasValue) query = query.Where(v => v.Category == category);
        var list = await query.OrderBy(v => v.Plate).ToListAsync();
        return list.Select(v => v.ToDto()).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<VehicleDetailDto>> Get(int id)
    {
        var v = await _db.Vehicles.AsNoTracking()
            .Include(x => x.MaintenanceRecords)
            .Include(x => x.Damages)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (v is null) return NotFound();
        var rentals = await _db.Rentals.AsNoTracking()
            .Include(r => r.Vehicle).Include(r => r.Customer).Include(r => r.Payments)
            .Where(r => r.VehicleId == id).OrderByDescending(r => r.StartDate).Take(50).ToListAsync();
        return new VehicleDetailDto(v.ToDto(),
            rentals.Select(r => r.ToSummary()).ToList(),
            v.MaintenanceRecords.OrderByDescending(m => m.Date).Select(m => m.ToDto()).ToList(),
            v.Damages.Where(d => !d.IsRepaired).OrderByDescending(d => d.CreatedAt).Select(d => d.ToDto(_signer)).ToList(),
            v.Damages.Where(d => d.IsRepaired).OrderByDescending(d => d.RepairedAt ?? d.CreatedAt).Select(d => d.ToDto(_signer)).ToList());
    }

    [HttpPost, Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<ActionResult<VehicleDto>> Create(VehicleUpsertRequest request)
    {
        var v = new Vehicle();
        v.Apply(request);
        v.Plate = NormalizePlate(request.Plate);
        var errors = EntityValidator.Validate(v);
        if (await _db.Vehicles.AnyAsync(x => x.Plate == v.Plate)) errors.Add("Bu plaka zaten kayıtlı.");
        if (v.Status == VehicleStatus.Rented) errors.Add("Araç 'Kirada' durumuna yalnızca teslim ile geçer.");
        if (errors.Count > 0) return BadRequest(new ApiError(errors[0], errors));

        _db.Vehicles.Add(v);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = v.Id }, v.ToDto());
    }

    [HttpPut("{id:int}"), Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<ActionResult<VehicleDto>> Update(int id, VehicleUpsertRequest request)
    {
        var v = await _db.Vehicles.FindAsync(id);
        if (v is null) return NotFound();
        var wasRented = v.Status == VehicleStatus.Rented;
        v.Apply(request);
        v.Plate = NormalizePlate(request.Plate);
        var errors = EntityValidator.Validate(v);
        if (await _db.Vehicles.AnyAsync(x => x.Plate == v.Plate && x.Id != id)) errors.Add("Bu plaka başka bir araçta kayıtlı.");
        var hasActive = await _db.Rentals.AnyAsync(r => r.VehicleId == id && r.Status == RentalStatus.Active);
        if (hasActive && v.Status != VehicleStatus.Rented) errors.Add("Araç şu an kirada. Durumu değiştirmek için önce iade alın.");
        if (!hasActive && !wasRented && v.Status == VehicleStatus.Rented) errors.Add("Araç 'Kirada' durumuna yalnızca teslim ile geçer.");
        if (errors.Count > 0) return BadRequest(new ApiError(errors[0], errors));

        await _db.SaveChangesAsync();
        return v.ToDto();
    }

    [HttpDelete("{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var v = await _db.Vehicles.FindAsync(id);
        if (v is null) return NotFound();
        if (await _db.Rentals.AnyAsync(r => r.VehicleId == id))
            return Problem("Kiralama geçmişi olan araç silinemez. Bunun yerine durumunu 'Hizmet Dışı' yapın.");
        _db.Vehicles.Remove(v);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPost("{id:int}/maintenance"), Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<ActionResult<MaintenanceDto>> AddMaintenance(int id, AddMaintenanceRequest request)
    {
        var v = await _db.Vehicles.FindAsync(id);
        if (v is null) return NotFound();
        if (string.IsNullOrWhiteSpace(request.Description)) return Problem("Yapılan işlem zorunludur.");
        if (request.Cost < 0) return Problem("Maliyet negatif olamaz.");
        var m = new MaintenanceRecord { VehicleId = id, Date = request.Date, Description = request.Description.Trim(), Mileage = request.Mileage, Cost = request.Cost };
        if (m.Mileage > v.Mileage) v.Mileage = m.Mileage.Value;
        _db.MaintenanceRecords.Add(m);
        await _db.SaveChangesAsync();
        return m.ToDto();
    }

    [HttpPost("{id:int}/damages/{damageId:int}/repaired"), Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<IActionResult> MarkRepaired(int id, int damageId)
    {
        var d = await _db.Damages.FirstOrDefaultAsync(x => x.Id == damageId && x.VehicleId == id);
        if (d is null) return NotFound();
        if (!d.IsRepaired)
        {
            d.IsRepaired = true;
            d.RepairedAt = _time.GetLocalNow().DateTime;
        }
        await _db.SaveChangesAsync();
        return NoContent();
    }

    /// <summary>Türk plakalarında yalnızca Latin harfleri (İ, Ş, Ç vb. yok) kullanıldığı için invariant büyük harf.</summary>
    private static string NormalizePlate(string plate) =>
        string.Join(' ', (plate ?? "").Replace('ı', 'i').Replace('İ', 'I').ToUpperInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
