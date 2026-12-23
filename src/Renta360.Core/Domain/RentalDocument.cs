using Renta360.Contracts;

namespace Renta360.Core.Domain;

/// <summary>Teslimde çekilen kimlik veya ehliyet fotoğrafı.</summary>
public class RentalDocument
{
    public int Id { get; set; }
    public int RentalId { get; set; }
    public Rental? Rental { get; set; }
    public DocumentType Type { get; set; }
    public string FilePath { get; set; } = "";
    public string ContentType { get; set; } = "image/jpeg";
    public DateTime TakenAt { get; set; }
    public int? UploadedByUserId { get; set; }
}
