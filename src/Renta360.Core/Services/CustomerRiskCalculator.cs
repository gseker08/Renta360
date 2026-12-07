using Renta360.Contracts;
using Renta360.Core.Domain;

namespace Renta360.Core.Services;

/// <summary>
/// Müşterinin geçmişinden 0-100 arası basit bir risk puanı hesaplar.
/// Geç iade: 15, kiralamada oluşan yeni hasar: 20, açık bakiye: 20, kara liste: 100.
/// </summary>
public static class CustomerRiskCalculator
{
    public static CustomerRiskDto Calculate(Customer customer, IEnumerable<Rental> rentals)
    {
        var list = rentals.Where(r => r.Status != RentalStatus.Cancelled).ToList();
        var late = list.Count(r => r.ActualReturnDate.HasValue && r.ActualReturnDate.Value > r.EndDate.AddHours(1)
                                   || r.IsOverdue);
        var damages = list.Sum(r => r.Damages.Count(d => d.DetectedAt == InspectionStage.Return));
        var balance = list.Where(r => r.Status is RentalStatus.Active or RentalStatus.Completed).Sum(r => Math.Max(0, r.Balance));

        var score = customer.IsBlacklisted ? 100 : Math.Min(100, late * 15 + damages * 20 + (balance > 0 ? 20 : 0));
        var level = score >= 60 ? RiskLevel.High : score >= 30 ? RiskLevel.Medium : RiskLevel.Low;
        return new CustomerRiskDto(score, level, list.Count, late, damages, balance);
    }
}
