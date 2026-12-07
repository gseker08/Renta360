using Renta360.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Renta360.Core.Data;
using Renta360.Core.Domain;
using Renta360.Core.Services;
using Renta360.Web.ViewModels;

namespace Renta360.Web.Controllers;

/// <summary>Kiralamalar ve kira sözleşmeleri.</summary>
public class RentalsController : Controller
{
    private readonly AppDbContext _db;
    private readonly RentalService _rentals;
    private readonly TimeProvider _time;

    public RentalsController(AppDbContext db, RentalService rentals, TimeProvider time)
    {
        _db = db;
        _rentals = rentals;
        _time = time;
    }

    private DateTime Now => _time.GetLocalNow().DateTime;

    public async Task<IActionResult> Index(string? q, RentalStatus? status, DateTime? from, DateTime? to, bool overdue = false)
    {
        var query = _db.Rentals.Include(r => r.Vehicle).Include(r => r.Customer).Include(r => r.Payments)
            .AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(r => r.ContractNumber.Contains(term) ||
                                     r.Vehicle!.Plate.Contains(term) ||
                                     r.Customer!.FirstName.Contains(term) || r.Customer.LastName.Contains(term) ||
                                     (r.Customer.CompanyName != null && r.Customer.CompanyName.Contains(term)));
        }
        if (status.HasValue) query = query.Where(r => r.Status == status);
        if (from.HasValue) query = query.Where(r => r.EndDate >= from.Value);
        if (to.HasValue) query = query.Where(r => r.StartDate < to.Value.AddDays(1));
        if (overdue)
        {
            var now = Now;
            query = query.Where(r => r.Status == RentalStatus.Active && r.EndDate < now);
        }

        ViewBag.Q = q;
        ViewBag.Status = status;
        ViewBag.From = from;
        ViewBag.To = to;
        ViewBag.Overdue = overdue;
        return View(await query.OrderByDescending(r => r.StartDate).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var rental = await LoadAsync(id);
        return rental is null ? NotFound() : View(rental);
    }

    /// <summary>Yazdırılabilir kira sözleşmesi.</summary>
    public async Task<IActionResult> Contract(int id)
    {
        var rental = await LoadAsync(id);
        return rental is null ? NotFound() : View(rental);
    }

    public async Task<IActionResult> Create(int? customerId, int? vehicleId, DateTime? start, DateTime? end)
    {
        var startDate = start ?? RoundUp(Now);
        var vm = new RentalCreateViewModel
        {
            CustomerId = customerId,
            VehicleId = vehicleId,
            StartDate = startDate,
            EndDate = end ?? startDate.AddDays(1),
        };
        await FillListsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(RentalCreateViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var rental = new Rental
            {
                CustomerId = vm.CustomerId!.Value,
                VehicleId = vm.VehicleId!.Value,
                StartDate = vm.StartDate,
                EndDate = vm.EndDate,
                PickupLocation = vm.PickupLocation,
                ReturnLocation = vm.ReturnLocation,
                DailyRate = vm.DailyRate ?? 0,
                Discount = vm.Discount,
                Deposit = vm.Deposit,
                Notes = vm.Notes,
                PickupMileage = vm.DeliverNow ? vm.PickupMileage : null,
                PickupFuel = vm.DeliverNow ? vm.PickupFuel : null,
            };
            var result = await _rentals.CreateAsync(rental, vm.DeliverNow);
            if (result.Succeeded)
            {
                TempData["Success"] = $"Kiralama oluşturuldu. Sözleşme No: {rental.ContractNumber}";
                return RedirectToAction(nameof(Details), new { id = rental.Id });
            }
            foreach (var e in result.Errors) ModelState.AddModelError("", e);
        }
        await FillListsAsync(vm);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Deliver(int id, int pickupMileage, FuelLevel pickupFuel)
    {
        var result = await _rentals.DeliverAsync(id, pickupMileage, pickupFuel);
        SetResultMessage(result, "Araç müşteriye teslim edildi.");
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Return(int id)
    {
        var rental = await LoadAsync(id);
        if (rental is null) return NotFound();
        if (rental.Status != RentalStatus.Active)
        {
            TempData["Error"] = "Yalnızca aktif kiralamalar iade alınabilir.";
            return RedirectToAction(nameof(Details), new { id });
        }
        return View(new RentalReturnViewModel
        {
            RentalId = id,
            Rental = rental,
            ReturnDate = RoundDown(Now),
            ReturnMileage = rental.PickupMileage,
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Return(RentalReturnViewModel vm)
    {
        if (ModelState.IsValid)
        {
            var result = await _rentals.ReturnAsync(vm.RentalId, vm.ReturnDate, vm.ReturnMileage!.Value, vm.ReturnFuel,
                vm.ExtraCharges, vm.ReturnNotes);
            if (result.Succeeded)
            {
                TempData["Success"] = "Araç iade alındı. Kalan bakiye ve depozito iadesini kontrol edin.";
                return RedirectToAction(nameof(Details), new { id = vm.RentalId });
            }
            foreach (var e in result.Errors) ModelState.AddModelError("", e);
        }
        vm.Rental = await LoadAsync(vm.RentalId);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        var result = await _rentals.CancelAsync(id);
        SetResultMessage(result, "Rezervasyon iptal edildi.");
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddPayment(int id, decimal amount, PaymentMethod method, PaymentType type, string? description)
    {
        var result = await _rentals.AddPaymentAsync(new Payment
        {
            RentalId = id,
            Amount = amount,
            Method = method,
            Type = type,
            Description = description,
            Date = Now,
        });
        SetResultMessage(result, "Ödeme kaydedildi.");
        return RedirectToAction(nameof(Details), new { id });
    }

    private Task<Rental?> LoadAsync(int id) => _db.Rentals
        .Include(r => r.Vehicle).Include(r => r.Customer)
        .Include(r => r.Payments.OrderBy(p => p.Date))
        .AsNoTracking()
        .FirstOrDefaultAsync(r => r.Id == id);

    private async Task FillListsAsync(RentalCreateViewModel vm)
    {
        vm.AvailableVehicles = vm.EndDate > vm.StartDate
            ? await _rentals.GetAvailableVehiclesAsync(vm.StartDate, vm.EndDate)
            : new List<Vehicle>();
        var customers = await _db.Customers.AsNoTracking()
            .OrderBy(c => c.FirstName).ThenBy(c => c.LastName).ToListAsync();
        vm.Customers = customers.Select(c => new SelectListItem(
            c.IsBlacklisted ? $"⛔ {c.FullName} (kara liste)" : $"{c.FullName} - {c.Phone}",
            c.Id.ToString(), c.Id == vm.CustomerId, c.IsBlacklisted)).ToList();
    }

    private void SetResultMessage(OperationResult result, string success)
    {
        if (result.Succeeded) TempData["Success"] = success;
        else TempData["Error"] = string.Join(" ", result.Errors);
    }

    private static DateTime RoundUp(DateTime d) => new DateTime(d.Year, d.Month, d.Day, d.Hour, 0, 0).AddHours(1);
    private static DateTime RoundDown(DateTime d) => new(d.Year, d.Month, d.Day, d.Hour, d.Minute / 15 * 15, 0);
}
