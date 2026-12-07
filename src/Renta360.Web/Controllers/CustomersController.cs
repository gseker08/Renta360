using Renta360.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Renta360.Core.Data;
using Renta360.Core.Domain;

namespace Renta360.Web.Controllers;

public class CustomersController : Controller
{
    private readonly AppDbContext _db;

    public CustomersController(AppDbContext db) => _db = db;

    public async Task<IActionResult> Index(string? q, CustomerType? type, bool blacklisted = false)
    {
        var query = _db.Customers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.FirstName.Contains(term) || c.LastName.Contains(term) ||
                                     (c.CompanyName != null && c.CompanyName.Contains(term)) ||
                                     c.Phone.Contains(term) ||
                                     (c.IdentityNumber != null && c.IdentityNumber.Contains(term)) ||
                                     (c.TaxNumber != null && c.TaxNumber.Contains(term)));
        }
        if (type.HasValue) query = query.Where(c => c.Type == type);
        if (blacklisted) query = query.Where(c => c.IsBlacklisted);

        ViewBag.Q = q;
        ViewBag.Type = type;
        ViewBag.Blacklisted = blacklisted;
        return View(await query.OrderBy(c => c.FirstName).ThenBy(c => c.LastName).ToListAsync());
    }

    public async Task<IActionResult> Details(int id)
    {
        var customer = await _db.Customers
            .Include(c => c.Rentals.OrderByDescending(r => r.StartDate)).ThenInclude(r => r.Vehicle)
            .Include(c => c.Rentals).ThenInclude(r => r.Payments)
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id);
        return customer is null ? NotFound() : View(customer);
    }

    public IActionResult Create() => View(new Customer());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Customer customer, string? returnTo)
    {
        await ValidateUniqueAsync(customer, null);
        if (!ModelState.IsValid) return View(customer);

        _db.Customers.Add(customer);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{customer.FullName} eklendi.";
        if (returnTo == "rental")
            return RedirectToAction("Create", "Rentals", new { customerId = customer.Id });
        return RedirectToAction(nameof(Details), new { id = customer.Id });
    }

    public async Task<IActionResult> Edit(int id)
    {
        var customer = await _db.Customers.FindAsync(id);
        return customer is null ? NotFound() : View(customer);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Customer input)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer is null) return NotFound();
        await ValidateUniqueAsync(input, id);
        if (!ModelState.IsValid) return View(input);

        input.Id = id;
        input.CreatedAt = customer.CreatedAt;
        _db.Entry(customer).CurrentValues.SetValues(input);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Müşteri bilgileri güncellendi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer is null) return NotFound();
        if (await _db.Rentals.AnyAsync(r => r.CustomerId == id))
        {
            TempData["Error"] = "Kiralama geçmişi olan müşteri silinemez.";
            return RedirectToAction(nameof(Details), new { id });
        }
        _db.Customers.Remove(customer);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{customer.FullName} silindi.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateUniqueAsync(Customer c, int? excludeId)
    {
        if (!string.IsNullOrWhiteSpace(c.IdentityNumber) &&
            await _db.Customers.AnyAsync(x => x.IdentityNumber == c.IdentityNumber && x.Id != (excludeId ?? 0)))
            ModelState.AddModelError(nameof(Customer.IdentityNumber), "Bu T.C. Kimlik No ile kayıtlı bir müşteri var.");
    }
}
