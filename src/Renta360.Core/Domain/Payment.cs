using Renta360.Contracts;
using System.ComponentModel.DataAnnotations;

namespace Renta360.Core.Domain;

public class Payment
{
    public int Id { get; set; }

    public int RentalId { get; set; }
    public Rental? Rental { get; set; }

    [Display(Name = "Tarih")]
    public DateTime Date { get; set; } = DateTime.Now;

    [Range(0.01, 10_000_000, ErrorMessage = "Tutar sıfırdan büyük olmalıdır.")]
    [Display(Name = "Tutar (₺)")]
    public decimal Amount { get; set; }

    [Display(Name = "Ödeme Yöntemi")]
    public PaymentMethod Method { get; set; } = PaymentMethod.CreditCard;

    [Display(Name = "Tür")]
    public PaymentType Type { get; set; } = PaymentType.Rental;

    [StringLength(300)]
    [Display(Name = "Açıklama")]
    public string? Description { get; set; }

    /// <summary>Yanlış girilen ödeme silinmez; iptal edilir ve hesaplara katılmaz.</summary>
    public DateTime? VoidedAt { get; set; }
    public int? VoidedByUserId { get; set; }

    [StringLength(300)]
    public string? VoidReason { get; set; }
}
