using Renta360.Contracts;
using System.ComponentModel.DataAnnotations;

namespace Renta360.Core.Domain;

public class Customer : IValidatableObject
{
    public int Id { get; set; }

    [Display(Name = "Müşteri Tipi")]
    public CustomerType Type { get; set; } = CustomerType.Individual;

    [Required(ErrorMessage = "Ad zorunludur."), StringLength(50)]
    [Display(Name = "Ad")]
    public string FirstName { get; set; } = "";

    [Required(ErrorMessage = "Soyad zorunludur."), StringLength(50)]
    [Display(Name = "Soyad")]
    public string LastName { get; set; } = "";

    [StringLength(150)]
    [Display(Name = "Firma Adı")]
    public string? CompanyName { get; set; }

    [StringLength(11, MinimumLength = 11, ErrorMessage = "T.C. Kimlik No 11 haneli olmalıdır.")]
    [RegularExpression(@"^\d{11}$", ErrorMessage = "T.C. Kimlik No yalnızca rakamlardan oluşmalıdır.")]
    [Display(Name = "T.C. Kimlik No")]
    public string? IdentityNumber { get; set; }

    [StringLength(20)]
    [Display(Name = "Vergi No")]
    public string? TaxNumber { get; set; }

    [StringLength(50)]
    [Display(Name = "Vergi Dairesi")]
    public string? TaxOffice { get; set; }

    [Required(ErrorMessage = "Telefon zorunludur."), StringLength(20)]
    [Display(Name = "Telefon")]
    public string Phone { get; set; } = "";

    [EmailAddress(ErrorMessage = "Geçerli bir e-posta girin."), StringLength(100)]
    [Display(Name = "E-posta")]
    public string? Email { get; set; }

    [StringLength(300)]
    [Display(Name = "Adres")]
    public string? Address { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Doğum Tarihi")]
    public DateTime? BirthDate { get; set; }

    [StringLength(20)]
    [Display(Name = "Ehliyet No")]
    public string? DriverLicenseNumber { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Ehliyet Tarihi")]
    public DateTime? DriverLicenseDate { get; set; }

    [Display(Name = "Kara Listede")]
    public bool IsBlacklisted { get; set; }

    [StringLength(1000)]
    [Display(Name = "Notlar")]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.Now;

    public List<Rental> Rentals { get; set; } = new();

    [Display(Name = "Müşteri")]
    public string FullName => Type == CustomerType.Corporate && !string.IsNullOrWhiteSpace(CompanyName)
        ? $"{CompanyName} ({FirstName} {LastName})"
        : $"{FirstName} {LastName}";

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Type == CustomerType.Corporate)
        {
            if (string.IsNullOrWhiteSpace(CompanyName))
                yield return new ValidationResult("Kurumsal müşteride firma adı zorunludur.", new[] { nameof(CompanyName) });
            if (string.IsNullOrWhiteSpace(TaxNumber))
                yield return new ValidationResult("Kurumsal müşteride vergi no zorunludur.", new[] { nameof(TaxNumber) });
        }
        else if (string.IsNullOrWhiteSpace(IdentityNumber))
        {
            yield return new ValidationResult("Bireysel müşteride T.C. Kimlik No zorunludur.", new[] { nameof(IdentityNumber) });
        }
    }
}
