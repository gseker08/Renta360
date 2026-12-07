using Renta360.Contracts;
using System.ComponentModel.DataAnnotations;

namespace Renta360.Core.Domain;

public class Vehicle
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Plaka zorunludur."), StringLength(15)]
    [Display(Name = "Plaka")]
    public string Plate { get; set; } = "";

    [Required(ErrorMessage = "Marka zorunludur."), StringLength(50)]
    [Display(Name = "Marka")]
    public string Brand { get; set; } = "";

    [Required(ErrorMessage = "Model zorunludur."), StringLength(50)]
    [Display(Name = "Model")]
    public string Model { get; set; } = "";

    [Range(1990, 2100, ErrorMessage = "Geçerli bir model yılı girin.")]
    [Display(Name = "Model Yılı")]
    public int Year { get; set; } = DateTime.Today.Year;

    [StringLength(30)]
    [Display(Name = "Renk")]
    public string? Color { get; set; }

    [Display(Name = "Kategori")]
    public VehicleCategory Category { get; set; } = VehicleCategory.Economy;

    [Display(Name = "Yakıt")]
    public FuelType FuelType { get; set; } = FuelType.Gasoline;

    [Display(Name = "Vites")]
    public TransmissionType Transmission { get; set; } = TransmissionType.Manual;

    [Range(0, 10_000_000, ErrorMessage = "Kilometre negatif olamaz.")]
    [Display(Name = "Kilometre")]
    public int Mileage { get; set; }

    [Range(0, 1_000_000, ErrorMessage = "Günlük ücret negatif olamaz.")]
    [Display(Name = "Günlük Ücret (₺)")]
    public decimal DailyRate { get; set; }

    [Display(Name = "Durum")]
    public VehicleStatus Status { get; set; } = VehicleStatus.Available;

    [StringLength(30)]
    [Display(Name = "Şasi No")]
    public string? ChassisNumber { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Sigorta Bitiş")]
    public DateTime? InsuranceExpiry { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Kasko Bitiş")]
    public DateTime? CascoExpiry { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Muayene Bitiş")]
    public DateTime? InspectionExpiry { get; set; }

    [StringLength(1000)]
    [Display(Name = "Notlar")]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<Rental> Rentals { get; set; } = new();

    public List<MaintenanceRecord> MaintenanceRecords { get; set; } = new();

    public List<DamageRecord> Damages { get; set; } = new();

    public string DisplayName => $"{Plate} - {Brand} {Model}";
}
