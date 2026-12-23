using System.ComponentModel.DataAnnotations;
using Renta360.Contracts;

namespace Renta360.Core.Domain;

/// <summary>İadede eklenen ücret kalemi. Toplamı <see cref="Rental.ExtraCharges"/> alanındadır.</summary>
public class RentalCharge
{
    public int Id { get; set; }
    public int RentalId { get; set; }
    public Rental? Rental { get; set; }
    public ChargeType Type { get; set; }
    public decimal Amount { get; set; }

    [StringLength(300)]
    public string? Description { get; set; }
}
