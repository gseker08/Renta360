using Renta360.Contracts;
using Renta360.Core.Domain;
using Renta360.Core.Services;

namespace Renta360.Tests;

/// <summary>Düzenleme, uzatma, iade hesabı, ödeme düzeltme ve hasar kaydı kuralları.</summary>
public class RentalChangeTests
{
    private static readonly DateTime Start = new(2026, 12, 7, 9, 0, 0); // TestContext saati 7 Aralık 10:00

    private static async Task<Rental> ActiveAsync(TestContext t, int days = 2, Vehicle? vehicle = null)
    {
        var r = await t.ReserveAsync(vehicle ?? t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(days));
        Assert.True((await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full)).Succeeded);
        return r;
    }

    private static UpdateRentalRequest Same(Rental r) => new()
    {
        VehicleId = r.VehicleId, StartDate = r.StartDate, EndDate = r.EndDate, DailyRate = r.DailyRate, Discount = r.Discount, Deposit = r.Deposit,
    };

    private static async Task PayAsync(TestContext t, Rental r, decimal amount, PaymentType type)
    {
        var result = await t.Rentals.AddPaymentAsync(new Payment { RentalId = r.Id, Amount = amount, Type = type });
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
    }

    [Fact]
    public async Task Overdue_vehicle_is_not_available_until_it_is_returned()
    {
        using var t = new TestContext(requireInspection: false);
        var r = await ActiveAsync(t);
        var later = Start.AddDays(10);
        Assert.True(await t.Rentals.IsVehicleAvailableAsync(r.VehicleId, later, later.AddDays(1)));

        t.Time.Advance(TimeSpan.FromDays(3));
        Assert.False(await t.Rentals.IsVehicleAvailableAsync(r.VehicleId, later, later.AddDays(1)));
        Assert.Empty(await t.Rentals.GetAvailableVehiclesAsync(later, later.AddDays(1)));

        Assert.True((await t.Rentals.ReturnAsync(r.Id, Start.AddDays(3), 10100, FuelLevel.Full, 0, null)).Succeeded);
        Assert.Single(await t.Rentals.GetAvailableVehiclesAsync(later, later.AddDays(1)));
    }

    [Fact]
    public async Task Update_recalculates_price_and_drops_the_signature_but_keeps_photos()
    {
        using var t = new TestContext();
        var r = await t.ReserveAsync(t.AddVehicle(rate: 1000), t.AddCustomer(), Start, Start.AddDays(2));
        await t.AddAllPhotosAsync(r.Id, InspectionStage.Pickup);
        await t.SignAsync(r.Id);
        var signature = r.SignaturePath!;

        var request = Same(r);
        request.EndDate = Start.AddDays(3);
        request.DailyRate = 900;
        request.Discount = 200;
        var (result, files) = await t.Rentals.UpdateAsync(r.Id, request);

        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        Assert.Equal(3, r.Days);
        Assert.Equal(2500, r.TotalAmount);
        Assert.Null(r.SignaturePath);
        Assert.Equal(new[] { signature }, files);
        Assert.Empty(await t.Inspection.GetMissingAnglesAsync(r.Id, InspectionStage.Pickup));
    }

    [Fact]
    public async Task Changing_the_vehicle_drops_photos_and_leaves_damage_on_the_old_vehicle()
    {
        using var t = new TestContext();
        var old = t.AddVehicle();
        var other = t.AddVehicle("34 TST 02");
        var r = await t.ReserveAsync(old, t.AddCustomer(), Start, Start.AddDays(2));
        await t.AddAllPhotosAsync(r.Id, InspectionStage.Pickup);
        await t.Inspection.AddDamageAsync(r.Id, InspectionStage.Pickup, PhotoAngle.Rear, "Çizik", DamageSeverity.Minor, null);

        var request = Same(r);
        request.VehicleId = other.Id;
        var (result, files) = await t.Rentals.UpdateAsync(r.Id, request);

        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        Assert.Equal(9, files.Count);
        Assert.Equal(9, (await t.Inspection.GetMissingAnglesAsync(r.Id, InspectionStage.Pickup)).Count);
        var damage = Assert.Single(t.Db.Damages);
        Assert.Equal(old.Id, damage.VehicleId);
        Assert.Null(damage.RentalId);
        Assert.Null(damage.PhotoId);
    }

    [Fact]
    public async Task Update_rejects_conflicts_and_active_rentals()
    {
        using var t = new TestContext(requireInspection: false);
        var v = t.AddVehicle();
        var r = await t.ReserveAsync(v, t.AddCustomer(), Start, Start.AddDays(2));
        await t.ReserveAsync(v, t.AddCustomer(), Start.AddDays(3), Start.AddDays(5));

        var request = Same(r);
        request.EndDate = Start.AddDays(4);
        Assert.Contains("çakışıyor", (await t.Rentals.UpdateAsync(r.Id, request)).Result.Errors[0]);

        Assert.True((await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full)).Succeeded);
        Assert.False((await t.Rentals.UpdateAsync(r.Id, Same(r))).Result.Succeeded);
    }

    [Fact]
    public async Task Extend_moves_the_return_date_and_keeps_history()
    {
        using var t = new TestContext(requireInspection: false);
        var v = t.AddVehicle(rate: 1000);
        var r = await ActiveAsync(t, vehicle: v);
        await t.ReserveAsync(v, t.AddCustomer(), Start.AddDays(5), Start.AddDays(6));

        var (_, blocked) = await t.Rentals.QuoteExtensionAsync(r.Id, Start.AddDays(6));
        Assert.False(blocked!.IsAvailable);
        Assert.Equal(Start.AddDays(5), blocked.NextReservationStart);
        Assert.False((await t.Rentals.ExtendAsync(r.Id, Start.AddDays(6), null)).Succeeded);
        Assert.False((await t.Rentals.ExtendAsync(r.Id, Start.AddDays(1), null)).Succeeded);

        Assert.True((await t.Rentals.ExtendAsync(r.Id, Start.AddDays(4), null)).Succeeded);
        Assert.Equal(4000, r.TotalAmount);
        Assert.Equal(Start.AddDays(4), r.EndDate);
        var extension = Assert.Single(t.Db.RentalExtensions);
        Assert.Equal(Start.AddDays(2), extension.PreviousEndDate);
        Assert.Equal(2000, extension.AddedAmount);
    }

    [Fact]
    public async Task Overdue_rental_can_be_extended()
    {
        using var t = new TestContext(requireInspection: false);
        var r = await ActiveAsync(t);
        t.Time.Advance(TimeSpan.FromDays(3));
        Assert.False((await t.Rentals.ExtendAsync(r.Id, Start.AddDays(2.5), null)).Succeeded); // hâlâ geçmişte
        Assert.True((await t.Rentals.ExtendAsync(r.Id, Start.AddDays(5), null)).Succeeded);
        Assert.False(r.EndDate < t.Time.GetLocalNow().DateTime);
    }

    [Fact]
    public async Task Return_stores_charge_items_and_settles_from_the_deposit()
    {
        using var t = new TestContext(requireInspection: false);
        var r = await ActiveAsync(t);
        await PayAsync(t, r, 1500, PaymentType.Rental);
        await PayAsync(t, r, 5000, PaymentType.Deposit);

        var (_, quote) = await t.Rentals.QuoteReturnAsync(r.Id, Start.AddDays(2), 864);
        Assert.Equal(2864, quote!.Total);
        Assert.Equal(1364, quote.Balance);
        Assert.Equal(5000, quote.DepositHeld);

        var charges = new[] { new ChargeDto(ChargeType.Fuel, 650, "1/4 depo"), new ChargeDto(ChargeType.Toll, 214, null), new ChargeDto(ChargeType.Damage, 0, null) };
        var tooMuch = await t.Rentals.ReturnAsync(r.Id, Start.AddDays(2), 10100, FuelLevel.Half, 0, null, charges,
            new SettlementRequest(1364, 0, PaymentMethod.Cash, 4000, PaymentMethod.Cash));
        Assert.False(tooMuch.Succeeded);
        var longNote = await t.Rentals.ReturnAsync(r.Id, Start.AddDays(2), 10100, FuelLevel.Half, 0, null,
            new[] { new ChargeDto(ChargeType.Toll, 214, new string('x', 301)) });
        Assert.False(longNote.Succeeded);
        Assert.Equal(RentalStatus.Active, r.Status);

        var ok = await t.Rentals.ReturnAsync(r.Id, Start.AddDays(2), 10100, FuelLevel.Half, 0, null, charges,
            new SettlementRequest(1364, 0, PaymentMethod.Cash, 3636, PaymentMethod.CreditCard));
        Assert.True(ok.Succeeded, string.Join(" ", ok.Errors));
        Assert.Equal(864, r.ExtraCharges);
        Assert.Equal(2, r.Charges.Count);
        Assert.Equal("1/4 depo", r.Charges.Single(c => c.Type == ChargeType.Fuel).Description);
        Assert.Equal(0, r.Balance);
        Assert.Equal(0, r.DepositHeld);
    }

    [Fact]
    public async Task Deposit_of_a_cancelled_reservation_can_be_refunded_but_not_exceeded()
    {
        using var t = new TestContext();
        var r = await t.ReserveAsync(t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(2));
        await PayAsync(t, r, 3000, PaymentType.Deposit);
        await PayAsync(t, r, 500, PaymentType.Rental);
        Assert.True((await t.Rentals.CancelAsync(r.Id)).Succeeded);

        Assert.False((await t.Rentals.AddPaymentAsync(new Payment { RentalId = r.Id, Amount = 100, Type = PaymentType.Rental })).Succeeded);
        Assert.False((await t.Rentals.AddPaymentAsync(new Payment { RentalId = r.Id, Amount = 3001, Type = PaymentType.DepositRefund })).Succeeded);
        await PayAsync(t, r, 3000, PaymentType.DepositRefund);
        await PayAsync(t, r, 500, PaymentType.RentalRefund);
        Assert.Equal(0, r.DepositHeld);
        Assert.Equal(0, r.PaidAmount);
    }

    [Fact]
    public async Task Voided_payment_stays_on_record_but_leaves_totals()
    {
        using var t = new TestContext(requireInspection: false);
        var r = await ActiveAsync(t);
        await PayAsync(t, r, 700, PaymentType.Rental);
        await PayAsync(t, r, 1000, PaymentType.Deposit);
        await PayAsync(t, r, 1000, PaymentType.DepositRefund);
        var (rent, deposit) = (r.Payments[0], r.Payments[1]);

        Assert.False((await t.Rentals.VoidPaymentAsync(r.Id, rent.Id, " ", null)).Succeeded);
        Assert.True((await t.Rentals.VoidPaymentAsync(r.Id, rent.Id, "Yanlış tutar", null)).Succeeded);
        Assert.False((await t.Rentals.VoidPaymentAsync(r.Id, rent.Id, "Tekrar", null)).Succeeded);
        Assert.Equal(0, r.PaidAmount);
        Assert.Equal(3, t.Db.Payments.Count());

        // İadesi girilmiş depozito, iade kaydı dururken iptal edilemez.
        Assert.False((await t.Rentals.VoidPaymentAsync(r.Id, deposit.Id, "Yanlış", null)).Succeeded);
        Assert.Null(deposit.VoidedAt);

        var dashboard = await new DashboardService(t.Db, t.Time).BuildAsync();
        Assert.Equal(0, dashboard.MonthRevenue);
        Assert.Equal(2000, dashboard.OutstandingBalance);
    }

    [Fact]
    public async Task Damage_is_linked_to_its_photo_and_follows_a_retake()
    {
        using var t = new TestContext();
        var r = await t.ReserveAsync(t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(2));
        var early = await t.Inspection.AddDamageAsync(r.Id, InspectionStage.Pickup, PhotoAngle.Left, "Göçük", DamageSeverity.Moderate, null, 0.5, 0.5);
        Assert.False(early.Result.Succeeded); // fotoğraf yokken yer işaretlenemez

        await t.AddAllPhotosAsync(r.Id, InspectionStage.Pickup);
        var (result, damage) = await t.Inspection.AddDamageAsync(r.Id, InspectionStage.Pickup, PhotoAngle.Left, "Göçük", DamageSeverity.Moderate, null, 0.62, 0.4);
        Assert.True(result.Succeeded, string.Join(" ", result.Errors));
        Assert.Equal(t.Db.RentalPhotos.Single(p => p.Angle == PhotoAngle.Left).Id, damage!.PhotoId);
        Assert.False((await t.Inspection.AddDamageAsync(r.Id, InspectionStage.Pickup, PhotoAngle.Left, "x", DamageSeverity.Minor, null, 1.2, 0.4)).Result.Succeeded);

        using var ms = new MemoryStream(TestImages.Jpeg);
        var (_, retake) = await t.Inspection.AddPhotoAsync(r.Id, InspectionStage.Pickup, PhotoAngle.Left, ms, "image/jpeg", ms.Length, null, null, null, null);
        Assert.Equal(retake!.Id, damage.PhotoId);
        Assert.Null(damage.MarkX);
    }

    [Fact]
    public async Task Damage_can_only_be_deleted_before_the_step_is_completed()
    {
        using var t = new TestContext();
        var r = await t.ReserveAsync(t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(2));
        await t.AddAllPhotosAsync(r.Id, InspectionStage.Pickup);
        var (_, first) = await t.Inspection.AddDamageAsync(r.Id, InspectionStage.Pickup, PhotoAngle.Left, "Yanlış", DamageSeverity.Minor, null);
        var (_, second) = await t.Inspection.AddDamageAsync(r.Id, InspectionStage.Pickup, PhotoAngle.Rear, "Çizik", DamageSeverity.Minor, null);
        Assert.True((await t.Inspection.DeleteDamageAsync(r.Id, first!.Id)).Succeeded);

        await t.SignAsync(r.Id);
        Assert.True((await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full)).Succeeded);
        Assert.False((await t.Inspection.DeleteDamageAsync(r.Id, second!.Id)).Succeeded);
    }

    [Fact]
    public async Task No_difference_needs_a_photo_and_is_cleared_by_new_damage()
    {
        using var t = new TestContext();
        var r = await t.ReserveAsync(t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(2));
        await t.AddAllPhotosAsync(r.Id, InspectionStage.Pickup);
        await t.SignAsync(r.Id);
        Assert.True((await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full)).Succeeded);
        Assert.False((await t.Inspection.MarkNoDifferenceAsync(r.Id, PhotoAngle.Front, 1)).Succeeded);

        await t.AddAllPhotosAsync(r.Id, InspectionStage.Return);
        Assert.True((await t.Inspection.MarkNoDifferenceAsync(r.Id, PhotoAngle.Front, 1)).Succeeded);
        var photo = t.Db.RentalPhotos.Single(p => p.Stage == InspectionStage.Return && p.Angle == PhotoAngle.Front);
        Assert.NotNull(photo.NoDifferenceAt);

        await t.Inspection.AddDamageAsync(r.Id, InspectionStage.Return, PhotoAngle.Front, "Çizik", DamageSeverity.Minor, null);
        Assert.Null(photo.NoDifferenceAt);
        Assert.False((await t.Inspection.MarkNoDifferenceAsync(r.Id, PhotoAngle.Front, 1)).Succeeded);
    }

    [Fact]
    public async Task Document_check_is_required_and_photos_are_required_by_default()
    {
        using var t = new TestContext();
        var r = await t.ReserveAsync(t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(2));
        await t.AddAllPhotosAsync(r.Id, InspectionStage.Pickup);
        t.Db.RentalDocuments.RemoveRange(t.Db.RentalDocuments);
        t.Db.SaveChanges();
        await t.SignAsync(r.Id);
        Assert.Contains("aslı", (await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full, documentsChecked: false)).Errors[0]);

        // Ayar hiç kaydedilmemişken de fotoğraf zorunludur.
        Assert.StartsWith("Eksik belge fotoğrafları", (await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full)).Errors[0]);

        await t.AddDocumentsAsync(r.Id);
        Assert.True((await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full, userId: 7)).Succeeded);
        Assert.Equal(7, r.DocumentsCheckedByUserId);
        Assert.NotNull(r.DocumentsCheckedAt);
    }

    [Fact]
    public async Task Document_photos_are_optional_when_the_setting_is_off()
    {
        using var t = new TestContext();
        var r = await t.ReserveAsync(t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(2));
        await t.AddAllPhotosAsync(r.Id, InspectionStage.Pickup);
        t.Db.RentalDocuments.RemoveRange(t.Db.RentalDocuments);
        t.Db.SaveChanges();
        await t.SignAsync(r.Id);
        t.Db.CompanySettings.Add(new CompanySettings { Name = "Test", Terms = "x", RequireDocumentPhotos = false });
        t.Db.SaveChanges();
        Assert.True((await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full)).Succeeded);
    }

    [Fact]
    public async Task Dashboard_lists_unreported_kabis_steps()
    {
        using var t = new TestContext(requireInspection: false);
        var r = await ActiveAsync(t);
        var service = new DashboardService(t.Db, t.Time);
        Assert.Equal(InspectionStage.Pickup, Assert.Single((await service.BuildAsync()).KabisReminders).Stage);

        r.KabisPickupReported = true;
        Assert.True((await t.Rentals.ReturnAsync(r.Id, Start.AddDays(1), 10100, FuelLevel.Full, 0, null)).Succeeded);
        Assert.Equal(InspectionStage.Return, Assert.Single((await service.BuildAsync()).KabisReminders).Stage);
    }
}
