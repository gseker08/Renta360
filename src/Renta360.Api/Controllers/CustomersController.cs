using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Renta360.Api.Infrastructure;
using Renta360.Contracts;
using Renta360.Core.Data;
using Renta360.Core.Domain;
using Renta360.Core.Services;

namespace Renta360.Api.Controllers;

public class CustomersController : ApiControllerBase
{
    private readonly AppDbContext _db;

    public CustomersController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<List<CustomerDto>> List([FromQuery] string? q, [FromQuery] bool blacklisted = false, [FromQuery] int take = 100)
    {
        var query = _db.Customers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim();
            query = query.Where(c => c.FirstName.Contains(term) || c.LastName.Contains(term) ||
                                     (c.CompanyName != null && c.CompanyName.Contains(term)) || c.Phone.Contains(term) ||
                                     (c.IdentityNumber != null && c.IdentityNumber.Contains(term)) ||
                                     (c.TaxNumber != null && c.TaxNumber.Contains(term)));
        }
        if (blacklisted) query = query.Where(c => c.IsBlacklisted);
        var list = await query.OrderBy(c => c.FirstName).ThenBy(c => c.LastName).Take(Math.Clamp(take, 1, 500)).ToListAsync();
        return list.Select(c => c.ToDto()).ToList();
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CustomerDetailDto>> Get(int id)
    {
        var c = await _db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        var rentals = await _db.Rentals.AsNoTracking()
            .Include(r => r.Vehicle).Include(r => r.Customer).Include(r => r.Payments).Include(r => r.Damages)
            .Where(r => r.CustomerId == id).OrderByDescending(r => r.StartDate).ToListAsync();
        var risk = CustomerRiskCalculator.Calculate(c, rentals);
        var paid = rentals.Where(r => r.Status != RentalStatus.Cancelled).Sum(r => r.PaidAmount);
        return new CustomerDetailDto(c.ToDto(), risk, paid, rentals.Select(r => r.ToSummary()).ToList());
    }

    [HttpPost, Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<ActionResult<CustomerDto>> Create(CustomerUpsertRequest request)
    {
        var c = new Customer();
        c.Apply(request);
        var errors = await ValidateAsync(c, null);
        if (errors.Count > 0) return BadRequest(new ApiError(errors[0], errors));
        _db.Customers.Add(c);
        await _db.SaveChangesAsync();
        return CreatedAtAction(nameof(Get), new { id = c.Id }, c.ToDto());
    }

    [HttpPut("{id:int}"), Authorize(Roles = Roles.AdminOrOffice)]
    public async Task<ActionResult<CustomerDto>> Update(int id, CustomerUpsertRequest request)
    {
        var c = await _db.Customers.FindAsync(id);
        if (c is null) return NotFound();
        c.Apply(request);
        var errors = await ValidateAsync(c, id);
        if (errors.Count > 0) return BadRequest(new ApiError(errors[0], errors));
        await _db.SaveChangesAsync();
        return c.ToDto();
    }

    [HttpDelete("{id:int}"), Authorize(Roles = Roles.Admin)]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await _db.Customers.FindAsync(id);
        if (c is null) return NotFound();
        if (await _db.Rentals.AnyAsync(r => r.CustomerId == id)) return Problem("Kiralama geçmişi olan müşteri silinemez.");
        _db.Customers.Remove(c);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<List<string>> ValidateAsync(Customer c, int? excludeId)
    {
        var errors = EntityValidator.Validate(c);
        if (!string.IsNullOrWhiteSpace(c.IdentityNumber) &&
            await _db.Customers.AnyAsync(x => x.IdentityNumber == c.IdentityNumber && x.Id != (excludeId ?? 0)))
            errors.Add("Bu T.C. Kimlik No ile kayıtlı bir müşteri var.");
        return errors;
    }
}
