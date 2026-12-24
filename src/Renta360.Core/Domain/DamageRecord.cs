using Renta360.Contracts;

namespace Renta360.Core.Domain;

/// <summary>
/// Araç üzerindeki hasar. Teslimde işaretlenen hasar "mevcut hasar" olarak, iadede
/// işaretlenen hasar ise o kiralamada oluşan "yeni hasar" olarak kaydedilir.
/// </summary>
public class DamageRecord
{
    public int Id { get; set; }
    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }
    public int? RentalId { get; set; }
    public Rental? Rental { get; set; }
    public PhotoAngle Angle { get; set; }
    public string Description { get; set; } = "";
    public DamageSeverity Severity { get; set; } = DamageSeverity.Minor;
    public InspectionStage DetectedAt { get; set; }
    public int? PhotoId { get; set; }

    /// <summary>Hasarın fotoğraftaki yeri; sol üst köşeden 0-1 arası oran.</summary>
    public double? MarkX { get; set; }
    public double? MarkY { get; set; }

    public bool IsRepaired { get; set; }
    public DateTime? RepairedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
