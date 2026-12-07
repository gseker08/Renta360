using Renta360.Contracts;
using Renta360.Core.Domain;
using Renta360.Core.Services;

namespace Renta360.Tests;

public class RentalServiceTests
{
    private static readonly DateTime Start = new(2026, 12, 10, 10, 0, 0);

    [Theory]
    [InlineData(24, 1)]
    [InlineData(1, 1)]
    [InlineData(25, 2)]
    [InlineData(72, 3)]
    [InlineData(73, 4)]
    public void CalculateDays_counts_every_started_24_hours(int hours, int expected) =>
        Assert.Equal(expected, RentalService.CalculateDays(Start, Start.AddHours(hours)));

    [Fact]
    public void CalculateTotal_never_negative() =>
        Assert.Equal(0, RentalService.CalculateTotal(100, 1, 500, 0));

    [Fact]
    public async Task Create_sets_reservation_price_and_sequential_contract_numbers()
    {
        using var t = new TestContext();
        var v = t.AddVehicle(rate: 1500);
        var c = t.AddCustomer();
        var r1 = await t.ReserveAsync(v, c, Start, Start.AddDays(3));
        var r2 = await t.ReserveAsync(v, c, Start.AddDays(5), Start.AddDays(6));

        Assert.Equal(RentalStatus.Reserved, r1.Status);
        Assert.Equal(3, r1.Days);
        Assert.Equal(4500, r1.TotalAmount);
        Assert.Equal("R360-202612-0001", r1.ContractNumber);
        Assert.Equal("R360-202612-0002", r2.ContractNumber);
    }

    [Fact]
    public async Task Create_rejects_overlapping_dates_but_allows_back_to_back()
    {
        using var t = new TestContext();
        var v = t.AddVehicle();
        var c = t.AddCustomer();
        await t.ReserveAsync(v, c, Start, Start.AddDays(2));

        var overlap = await t.Rentals.CreateAsync(new Rental { VehicleId = v.Id, CustomerId = c.Id, StartDate = Start.AddDays(1), EndDate = Start.AddDays(4) });
        Assert.False(overlap.Succeeded);
        Assert.Contains(overlap.Errors, e => e.Contains("çakışıyor"));

        var adjacent = await t.Rentals.CreateAsync(new Rental { VehicleId = v.Id, CustomerId = c.Id, StartDate = Start.AddDays(2), EndDate = Start.AddDays(3) });
        Assert.True(adjacent.Succeeded);
    }

    [Fact]
    public async Task Create_rejects_blacklisted_customer_and_vehicle_in_maintenance()
    {
        using var t = new TestContext();
        var r1 = await t.Rentals.CreateAsync(new Rental { VehicleId = t.AddVehicle().Id, CustomerId = t.AddCustomer(blacklisted: true).Id, StartDate = Start, EndDate = Start.AddDays(1) });
        Assert.Contains(r1.Errors, e => e.Contains("kara listede"));

        var r2 = await t.Rentals.CreateAsync(new Rental { VehicleId = t.AddVehicle("34 TST 02", status: VehicleStatus.Maintenance).Id, CustomerId = t.AddCustomer().Id, StartDate = Start, EndDate = Start.AddDays(1) });
        Assert.Contains(r2.Errors, e => e.Contains("kiralanamaz"));
    }

    [Fact]
    public async Task Deliver_requires_all_photos_and_signature()
    {
        using var t = new TestContext();
        var v = t.AddVehicle();
        var r = await t.ReserveAsync(v, t.AddCustomer(), Start, Start.AddDays(2));

        var noPhotos = await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full);
        Assert.Contains(noPhotos.Errors, e => e.StartsWith("Eksik teslim fotoğrafları"));

        await t.AddAllPhotosAsync(r.Id, InspectionStage.Pickup);
        var noSignature = await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full);
        Assert.Contains(noSignature.Errors, e => e.Contains("imza"));

        await t.SignAsync(r.Id);
        var ok = await t.Rentals.DeliverAsync(r.Id, 10050, FuelLevel.Full);
        Assert.True(ok.Succeeded, string.Join(" ", ok.Errors));
        Assert.Equal(RentalStatus.Active, r.Status);
        Assert.Equal(VehicleStatus.Rented, v.Status);
        Assert.Equal(10050, v.Mileage);
    }

    [Fact]
    public async Task Deliver_rejects_mileage_lower_than_vehicle()
    {
        using var t = new TestContext(requireInspection: false);
        var r = await t.ReserveAsync(t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(2));
        var result = await t.Rentals.DeliverAsync(r.Id, 9000, FuelLevel.Full);
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Return_requires_photos_then_recalculates_price_on_actual_days()
    {
        using var t = new TestContext();
        var v = t.AddVehicle(rate: 1000);
        var r = await t.ReserveAsync(v, t.AddCustomer(), Start, Start.AddDays(2));
        await t.AddAllPhotosAsync(r.Id, InspectionStage.Pickup);
        await t.SignAsync(r.Id);
        Assert.True((await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full)).Succeeded);

        var noPhotos = await t.Rentals.ReturnAsync(r.Id, Start.AddDays(3), 10500, FuelLevel.Half, 0, null);
        Assert.Contains(noPhotos.Errors, e => e.StartsWith("Eksik iade fotoğrafları"));

        await t.AddAllPhotosAsync(r.Id, InspectionStage.Return);
        // 2 gün planlandı, 3 gün 2 saat sonra döndü: 4 gün ücret + 300 ek ücret
        var ok = await t.Rentals.ReturnAsync(r.Id, Start.AddDays(3).AddHours(2), 10500, FuelLevel.Half, 300, "yakıt");
        Assert.True(ok.Succeeded, string.Join(" ", ok.Errors));
        Assert.Equal(RentalStatus.Completed, r.Status);
        Assert.Equal(4, r.Days);
        Assert.Equal(4300, r.TotalAmount);
        Assert.Equal(VehicleStatus.Available, v.Status);
        Assert.Equal(10500, v.Mileage);
    }

    [Fact]
    public async Task Photos_are_only_accepted_in_the_matching_stage()
    {
        using var t = new TestContext();
        var r = await t.ReserveAsync(t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(2));
        using var ms = new MemoryStream(TestImages.Jpeg);
        var (res, _) = await t.Inspection.AddPhotoAsync(r.Id, InspectionStage.Return, PhotoAngle.Front, ms, "image/jpeg", 1, null, null, null, null);
        Assert.False(res.Succeeded);

        var (bad, _) = await t.Inspection.AddPhotoAsync(r.Id, InspectionStage.Pickup, PhotoAngle.Front, ms, "application/pdf", 1, null, null, null, null);
        Assert.False(bad.Succeeded);

        // Başlık "image/jpeg" dese de içerik fotoğraf değilse reddedilir.
        using var fake = new MemoryStream("%PDF-1.4"u8.ToArray());
        var (spoofed, _) = await t.Inspection.AddPhotoAsync(r.Id, InspectionStage.Pickup, PhotoAngle.Front, fake, "image/jpeg", fake.Length, null, null, null, null);
        Assert.Contains("geçerli bir fotoğraf değil", spoofed.Errors[0]);
    }

    [Fact]
    public async Task Retaking_a_photo_replaces_the_previous_one()
    {
        using var t = new TestContext();
        var r = await t.ReserveAsync(t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(2));
        for (var i = 0; i < 2; i++)
        {
            using var ms = new MemoryStream(TestImages.Jpeg);
            await t.Inspection.AddPhotoAsync(r.Id, InspectionStage.Pickup, PhotoAngle.Front, ms, "image/jpeg", 1, null, null, null, null);
        }
        Assert.Single(t.Db.RentalPhotos.Where(p => p.RentalId == r.Id));
        Assert.Equal(8, (await t.Inspection.GetMissingAnglesAsync(r.Id, InspectionStage.Pickup)).Count);
    }

    [Fact]
    public async Task Cancel_only_allowed_for_reservations()
    {
        using var t = new TestContext(requireInspection: false);
        var r = await t.ReserveAsync(t.AddVehicle(), t.AddCustomer(), Start, Start.AddDays(2));
        Assert.True((await t.Rentals.DeliverAsync(r.Id, 10000, FuelLevel.Full)).Succeeded);
        Assert.False((await t.Rentals.CancelAsync(r.Id)).Succeeded);
    }

    [Fact]
    public async Task Payments_reduce_balance_and_deposits_do_not()
    {
        using var t = new TestContext(requireInspection: false);
        var r = await t.ReserveAsync(t.AddVehicle(rate: 1000), t.AddCustomer(), Start, Start.AddDays(2));
        await t.Rentals.AddPaymentAsync(new Payment { RentalId = r.Id, Amount = 500, Type = PaymentType.Rental });
        await t.Rentals.AddPaymentAsync(new Payment { RentalId = r.Id, Amount = 3000, Type = PaymentType.Deposit });
        Assert.Equal(1500, r.Balance);
        Assert.Equal(3000, r.DepositHeld);
        Assert.False((await t.Rentals.AddPaymentAsync(new Payment { RentalId = r.Id, Amount = 0 })).Succeeded);
    }
}
