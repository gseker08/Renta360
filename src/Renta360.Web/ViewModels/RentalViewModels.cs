using Renta360.Contracts;
using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Renta360.Core.Domain;

namespace Renta360.Web.ViewModels;

public class RentalCreateViewModel
{
    [Required(ErrorMessage = "Müşteri seçin.")]
    [Display(Name = "Müşteri")]
    public int? CustomerId { get; set; }

    [Required(ErrorMessage = "Araç seçin.")]
    [Display(Name = "Araç")]
    public int? VehicleId { get; set; }

    [Required]
    [Display(Name = "Alış Tarihi")]
    public DateTime StartDate { get; set; }

    [Required]
    [Display(Name = "Dönüş Tarihi")]
    public DateTime EndDate { get; set; }

    [StringLength(100)]
    [Display(Name = "Alış Yeri")]
    public string? PickupLocation { get; set; } = "Merkez Ofis";

    [StringLength(100)]
    [Display(Name = "Dönüş Yeri")]
    public string? ReturnLocation { get; set; } = "Merkez Ofis";

    [Range(0, 1_000_000)]
    [Display(Name = "Günlük Ücret (₺)")]
    public decimal? DailyRate { get; set; }

    [Range(0, 10_000_000)]
    [Display(Name = "İndirim (₺)")]
    public decimal Discount { get; set; }

    [Range(0, 10_000_000)]
    [Display(Name = "Depozito (₺)")]
    public decimal Deposit { get; set; }

    [StringLength(1000)]
    [Display(Name = "Notlar")]
    public string? Notes { get; set; }

    [Display(Name = "Aracı şimdi teslim et")]
    public bool DeliverNow { get; set; }

    [Display(Name = "Çıkış Km")]
    public int? PickupMileage { get; set; }

    [Display(Name = "Çıkış Yakıt")]
    public FuelLevel PickupFuel { get; set; } = FuelLevel.Full;

    public List<Vehicle> AvailableVehicles { get; set; } = new();
    public List<SelectListItem> Customers { get; set; } = new();
}

public class RentalReturnViewModel
{
    public int RentalId { get; set; }
    public Rental? Rental { get; set; }

    [Required]
    [Display(Name = "İade Tarihi")]
    public DateTime ReturnDate { get; set; }

    [Required(ErrorMessage = "Dönüş km zorunludur.")]
    [Display(Name = "Dönüş Km")]
    public int? ReturnMileage { get; set; }

    [Display(Name = "Dönüş Yakıt")]
    public FuelLevel ReturnFuel { get; set; } = FuelLevel.Full;

    [Range(0, 10_000_000, ErrorMessage = "Ek ücret negatif olamaz.")]
    [Display(Name = "Ek Ücretler (₺)")]
    public decimal ExtraCharges { get; set; }

    [StringLength(1000)]
    [Display(Name = "Hasar / Dönüş Notu")]
    public string? ReturnNotes { get; set; }
}
