using Renta360.Contracts;

namespace Renta360.Core.Domain;

/// <summary>Teslim veya iadede çekilen, zaman ve konum damgalı araç fotoğrafı.</summary>
public class RentalPhoto
{
    public int Id { get; set; }
    public int RentalId { get; set; }
    public Rental? Rental { get; set; }
    public InspectionStage Stage { get; set; }
    public PhotoAngle Angle { get; set; }
    public string FilePath { get; set; } = "";
    public string ContentType { get; set; } = "image/jpeg";
    public DateTime TakenAt { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public int? UploadedByUserId { get; set; }

    /// <summary>İade fotoğrafında: personelin teslim fotoğrafıyla karşılaştırıp "fark yok" dediği an.</summary>
    public DateTime? NoDifferenceAt { get; set; }
    public int? NoDifferenceByUserId { get; set; }
}
