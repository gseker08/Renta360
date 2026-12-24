using Renta360.Contracts;
using System.ComponentModel.DataAnnotations;

namespace Renta360.Core.Domain;

/// <summary>
/// Bir kiralama işlemi ve ona bağlı kira sözleşmesi.
/// Her kiralamanın benzersiz bir sözleşme numarası vardır.
/// </summary>
public class Rental
{
    public int Id { get; set; }

    [Display(Name = "Sözleşme No")]
    public string ContractNumber { get; set; } = "";

    [Display(Name = "Araç")]
    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }

    [Display(Name = "Müşteri")]
    public int CustomerId { get; set; }
    public Customer? Customer { get; set; }

    [Display(Name = "Durum")]
    public RentalStatus Status { get; set; } = RentalStatus.Reserved;

    [Display(Name = "Alış Tarihi")]
    public DateTime StartDate { get; set; }

    [Display(Name = "Planlanan Dönüş")]
    public DateTime EndDate { get; set; }

    [Display(Name = "Gerçek Dönüş")]
    public DateTime? ActualReturnDate { get; set; }

    [StringLength(100)]
    [Display(Name = "Alış Yeri")]
    public string? PickupLocation { get; set; }

    [StringLength(100)]
    [Display(Name = "Dönüş Yeri")]
    public string? ReturnLocation { get; set; }

    [Display(Name = "Çıkış Km")]
    public int? PickupMileage { get; set; }

    [Display(Name = "Dönüş Km")]
    public int? ReturnMileage { get; set; }

    [Display(Name = "Çıkış Yakıt")]
    public FuelLevel? PickupFuel { get; set; }

    [Display(Name = "Dönüş Yakıt")]
    public FuelLevel? ReturnFuel { get; set; }

    [Display(Name = "Günlük Ücret (₺)")]
    public decimal DailyRate { get; set; }

    [Display(Name = "Gün")]
    public int Days { get; set; }

    [Display(Name = "İndirim (₺)")]
    public decimal Discount { get; set; }

    [Display(Name = "Ek Ücretler (₺)")]
    public decimal ExtraCharges { get; set; }

    [Display(Name = "Depozito (₺)")]
    public decimal Deposit { get; set; }

    [Display(Name = "Toplam Tutar (₺)")]
    public decimal TotalAmount { get; set; }

    [StringLength(1000)]
    [Display(Name = "Notlar")]
    public string? Notes { get; set; }

    [StringLength(1000)]
    [Display(Name = "Hasar / Dönüş Notu")]
    public string? ReturnNotes { get; set; }

    /// <summary>Müşterinin teslimde ekranda attığı imzanın dosya yolu.</summary>
    public string? SignaturePath { get; set; }
    public DateTime? SignedAt { get; set; }

    /// <summary>Teslim anında dondurulan imzalı sözleşme PDF'i. Sonraki değişikliklerden etkilenmez.</summary>
    public string? ContractPath { get; set; }

    /// <summary>İade tamamlanınca üretilen iade belgesi.</summary>
    public string? ReturnReportPath { get; set; }

    /// <summary>Kimlik ve ehliyetin aslını gören personel ve zamanı.</summary>
    public DateTime? DocumentsCheckedAt { get; set; }
    public int? DocumentsCheckedByUserId { get; set; }

    [Display(Name = "KABİS Teslim Bildirimi")]
    public bool KabisPickupReported { get; set; }

    [Display(Name = "KABİS İade Bildirimi")]
    public bool KabisReturnReported { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<Payment> Payments { get; set; } = new();
    public List<RentalPhoto> Photos { get; set; } = new();
    public List<DamageRecord> Damages { get; set; } = new();
    public List<RentalCharge> Charges { get; set; } = new();
    public List<RentalExtension> Extensions { get; set; } = new();
    public List<RentalDocument> Documents { get; set; } = new();

    /// <summary>Kira ve ek ücret tahsilatından kira iadeleri düşülmüş tutar (depozito hariç).</summary>
    [Display(Name = "Tahsil Edilen (₺)")]
    public decimal PaidAmount => Sum(PaymentType.Rental) + Sum(PaymentType.ExtraCharge) - Sum(PaymentType.RentalRefund);

    [Display(Name = "Kalan Borç (₺)")]
    public decimal Balance => Status == RentalStatus.Cancelled ? 0 : TotalAmount - PaidAmount;

    public decimal DepositHeld => Sum(PaymentType.Deposit) - Sum(PaymentType.DepositRefund);

    private decimal Sum(PaymentType type) => Payments.Where(p => p.Type == type && p.VoidedAt is null).Sum(p => p.Amount);

    public bool IsOverdue => Status == RentalStatus.Active && EndDate < DateTime.Now;
}
