using Renta360.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Renta360.Core.Data;
using Renta360.Core.Domain;

namespace Renta360.Web.Controllers;

public class VehiclesController : Controller
{
    private readonly AppDbContext _db;

    public VehiclesController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? q, VehicleStatus? status, VehicleCategory? category)
    {
        var query = _db.Vehicles.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(v => v.Plate.Contains(term) || v.Brand.Contains(term) || v.Model.Contains(term));
        }
        if (status.HasValue) query = query.Where(v => v.Status == status);
        if (category.HasValue) query = query.Where(v => v.Category == category);

        ViewBag.Q = q;
        ViewBag.Status = status;
        ViewBag.Category = category;
        return View(await query.OrderBy(v => v.Plate).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var vehicle = await _db.Vehicles
            .Include(v => v.Rentals.OrderByDescending(r => r.StartDate)).ThenInclude(r => r.Customer)
            .Include(v => v.MaintenanceRecords.OrderByDescending(m => m.Date))
            .AsNoTracking()
            .FirstOrDefaultAsync(v => v.Id == id);
        return vehicle is null ? NotFound() : View(vehicle);
    }

    public IActionResult Create() => View(new Vehicle());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Vehicle vehicle)
    {
        vehicle.Plate = NormalizePlate(vehicle.Plate);
        if (await _db.Vehicles.AnyAsync(v => v.Plate == vehicle.Plate))
            ModelState.AddModelError(nameof(Vehicle.Plate), "Bu plaka zaten kayıtlı.");
        if (vehicle.Status == VehicleStatus.Rented)
            ModelState.AddModelError(nameof(Vehicle.Status), "Araç 'Kirada' durumuna yalnızca kiralama ile geçer.");
        if (!ModelState.IsValid) return View(vehicle);

        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{vehicle.Plate} plakalı araç eklendi.";
        return RedirectToAction(nameof(Details), new { id = vehicle.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var vehicle = await _db.Vehicles.FindAsync(id);
        return vehicle is null ? NotFound() : View(vehicle);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Vehicle input)
    {
        var vehicle = await _db.Vehicles.FindAsync(id);
        if (vehicle is null) return NotFound();

        input.Plate = NormalizePlate(input.Plate);
        if (await _db.Vehicles.AnyAsync(v => v.Plate == input.Plate && v.Id != id))
            ModelState.AddModelError(nameof(Vehicle.Plate), "Bu plaka başka bir araçta kayıtlı.");

        var hasActiveRental = await _db.Rentals.AnyAsync(r => r.VehicleId == id && r.Status == RentalStatus.Active);
        if (hasActiveRental && input.Status != VehicleStatus.Rented)
            ModelState.AddModelError(nameof(Vehicle.Status), "Araç şu an kirada. Durumu değiştirmek için önce iade alın.");
        if (!hasActiveRental && input.Status == VehicleStatus.Rented)
            ModelState.AddModelError(nameof(Vehicle.Status), "Araç 'Kirada' durumuna yalnızca kiralama ile geçer.");
        if (!ModelState.IsValid) return View(input);

        input.Id = id;
        input.CreatedAt = vehicle.CreatedAt;
        _db.Entry(vehicle).CurrentValues.SetValues(input);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Araç bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var vehicle = await _db.Vehicles.FindAsync(id);
        if (vehicle is null) return NotFound();
        if (await _db.Rentals.AnyAsync(r => r.VehicleId == id))
        {
            TempData["Error"] = "Kiralama geçmişi olan araç silinemez. Bunun yerine durumunu 'Hizmet Dışı' yapın.";
            return RedirectToAction(nameof(Details), new { id });
        }
        _db.Vehicles.Remove(vehicle);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{vehicle.Plate} silindi.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddMaintenance(int id, MaintenanceRecord record)
    {
        var vehicle = await _db.Vehicles.FindAsync(id);
        if (vehicle is null) return NotFound();
        ModelState.Remove(nameof(MaintenanceRecord.Vehicle));
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Details), new { id });
        }
        record.Id = 0;
        record.VehicleId = id;
        if (record.Mileage > vehicle.Mileage) vehicle.Mileage = record.Mileage.Value;
        _db.MaintenanceRecords.Add(record);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Bakım kaydı eklendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    private static string NormalizePlate(string plate) =>
        string.Join(' ', (plate ?? "").ToUpper(new System.Globalization.CultureInfo("tr-TR"))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries));
}
