namespace Renta360.Core.Domain;

/// <summary>Aktif kiralamada yapılan süre uzatma. İmzalı sözleşme değişmediği için ayrı kaydedilir.</summary>
public class RentalExtension
{
    public int Id { get; set; }
    public int RentalId { get; set; }
    public Rental? Rental { get; set; }
    public DateTime PreviousEndDate { get; set; }
    public DateTime NewEndDate { get; set; }
    public decimal AddedAmount { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? CreatedByUserId { get; set; }
}
