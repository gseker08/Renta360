using Renta360.Contracts;
using Renta360.Core.Domain;
using Renta360.Core.Services;

namespace Renta360.Tests;

public class MiscTests
{
    [Fact]
    public async Task LocalFileStorage_rejects_path_traversal()
    {
        var root = Path.Combine(Path.GetTempPath(), "r360-fs-" + Guid.NewGuid().ToString("N"));
        var fs = new LocalFileStorage(root);
        var path = await fs.SaveAsync("../../etc", "../passwd", new MemoryStream(new byte[] { 1 }));
        Assert.DoesNotContain("..", path);
        Assert.StartsWith(Path.GetFullPath(root), Path.GetFullPath(Path.Combine(root, path)));
        Assert.Throws<InvalidOperationException>(() => fs.OpenRead("../../etc/passwd"));
        Directory.Delete(root, true);
    }

    [Fact]
    public void Risk_score_counts_late_returns_damages_and_balance()
    {
        var c = new Customer { FirstName = "A", LastName = "B" };
        var late = new Rental { Status = RentalStatus.Completed, EndDate = new DateTime(2026, 1, 2), ActualReturnDate = new DateTime(2026, 1, 3), TotalAmount = 100 };
        late.Payments.Add(new Payment { Amount = 100, Type = PaymentType.Rental });
        var damaged = new Rental { Status = RentalStatus.Completed, EndDate = new DateTime(2026, 2, 2), ActualReturnDate = new DateTime(2026, 2, 2), TotalAmount = 200 };
        damaged.Damages.Add(new DamageRecord { DetectedAt = InspectionStage.Return });

        var risk = CustomerRiskCalculator.Calculate(c, new[] { late, damaged });
        Assert.Equal(15 + 20 + 20, risk.Score);
        Assert.Equal(RiskLevel.Medium, risk.Level);
        Assert.Equal(200, risk.OpenBalance);

        c.IsBlacklisted = true;
        Assert.Equal(RiskLevel.High, CustomerRiskCalculator.Calculate(c, Array.Empty<Rental>()).Level);
    }
}
