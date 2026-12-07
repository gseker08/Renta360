using Renta360.Contracts;
using System.ComponentModel.DataAnnotations;

namespace Renta360.Core.Domain;

public class MaintenanceRecord
{
    public int Id { get; set; }

    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Tarih")]
    public DateTime Date { get; set; } = DateTime.Today;

    [Required(ErrorMessage = "Açıklama zorunludur."), StringLength(300)]
    [Display(Name = "Yapılan İşlem")]
    public string Description { get; set; } = "";

    [Display(Name = "Kilometre")]
    public int? Mileage { get; set; }

    [Range(0, 10_000_000)]
    [Display(Name = "Maliyet (₺)")]
    public decimal Cost { get; set; }
}
