using System.ComponentModel.DataAnnotations;

namespace Renta360.Core.Domain;

/// <summary>Yöneticinin uygulamadan değiştirdiği işletme ayarları. Tek satırdır; satır yoksa yapılandırma geçerlidir.</summary>
public class CompanySettings
{
    public const int SingletonId = 1;

    public int Id { get; set; } = SingletonId;

    [Required(ErrorMessage = "İşletme adı zorunludur."), StringLength(150, ErrorMessage = "İşletme adı en fazla 150 karakter olabilir.")]
    public string Name { get; set; } = "";

    [StringLength(300, ErrorMessage = "Adres en fazla 300 karakter olabilir.")]
    public string? Address { get; set; }

    [StringLength(30, ErrorMessage = "Telefon en fazla 30 karakter olabilir.")]
    public string? Phone { get; set; }

    [StringLength(50, ErrorMessage = "Vergi dairesi en fazla 50 karakter olabilir.")]
    public string? TaxOffice { get; set; }

    [StringLength(20, ErrorMessage = "Vergi no en fazla 20 karakter olabilir.")]
    public string? TaxNumber { get; set; }

    /// <summary>Sözleşme şartları, her satırda bir madde.</summary>
    [StringLength(8000, ErrorMessage = "Sözleşme şartları en fazla 8000 karakter olabilir.")]
    public string Terms { get; set; } = "";

    [Range(1, 365, ErrorMessage = "Uyarı günü 1 ile 365 arasında olmalıdır.")]
    public int AlertDays { get; set; } = 30;

    /// <summary>Teslimden önce kimlik ve ehliyet fotoğrafı istensin mi?</summary>
    public bool RequireDocumentPhotos { get; set; } = true;
}
