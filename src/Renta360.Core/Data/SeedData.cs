using Renta360.Core.Domain;
using Renta360.Contracts;

namespace Renta360.Core.Data;

/// <summary>Boş veritabanına örnek veriler ekler (yalnızca geliştirme ortamında).</summary>
public static class SeedData
{
    public static void Initialize(AppDbContext db)
    {
        if (db.Vehicles.Any()) return;

        var today = DateTime.Today;
        var vehicles = new List<Vehicle>
        {
            new() { Plate = "34 ABC 123", Brand = "Renault", Model = "Clio", Year = 2023, Color = "Beyaz", Category = VehicleCategory.Economy, FuelType = FuelType.Gasoline, Transmission = TransmissionType.Manual, Mileage = 28500, DailyRate = 1200, InsuranceExpiry = today.AddDays(20), InspectionExpiry = today.AddMonths(14) },
            new() { Plate = "34 DEF 456", Brand = "Fiat", Model = "Egea", Year = 2024, Color = "Gri", Category = VehicleCategory.Economy, FuelType = FuelType.Diesel, Transmission = TransmissionType.Manual, Mileage = 15200, DailyRate = 1300, InsuranceExpiry = today.AddMonths(8), InspectionExpiry = today.AddMonths(20) },
            new() { Plate = "06 GHI 789", Brand = "Toyota", Model = "Corolla", Year = 2024, Color = "Siyah", Category = VehicleCategory.Compact, FuelType = FuelType.Hybrid, Transmission = TransmissionType.Automatic, Mileage = 9800, DailyRate = 1900, InsuranceExpiry = today.AddMonths(6), InspectionExpiry = today.AddDays(12) },
            new() { Plate = "35 JKL 321", Brand = "Volkswagen", Model = "Passat", Year = 2022, Color = "Lacivert", Category = VehicleCategory.Premium, FuelType = FuelType.Diesel, Transmission = TransmissionType.Automatic, Mileage = 61000, DailyRate = 2800, InsuranceExpiry = today.AddMonths(3), InspectionExpiry = today.AddMonths(9) },
            new() { Plate = "34 MNO 654", Brand = "Dacia", Model = "Duster", Year = 2023, Color = "Turuncu", Category = VehicleCategory.Suv, FuelType = FuelType.Diesel, Transmission = TransmissionType.Manual, Mileage = 33400, DailyRate = 1700, Status = VehicleStatus.Maintenance, InsuranceExpiry = today.AddMonths(10), InspectionExpiry = today.AddMonths(18) },
            new() { Plate = "16 PRS 987", Brand = "Ford", Model = "Transit Custom", Year = 2021, Color = "Beyaz", Category = VehicleCategory.Van, FuelType = FuelType.Diesel, Transmission = TransmissionType.Manual, Mileage = 112000, DailyRate = 2400, InsuranceExpiry = today.AddMonths(5), InspectionExpiry = today.AddMonths(2) },
        };
        db.Vehicles.AddRange(vehicles);

        var customers = new List<Customer>
        {
            new() { FirstName = "Ahmet", LastName = "Yılmaz", IdentityNumber = "12345678901", Phone = "0532 111 22 33", Email = "ahmet@example.com", DriverLicenseNumber = "B-123456", DriverLicenseDate = new DateTime(2010, 5, 12), BirthDate = new DateTime(1985, 3, 4), Address = "Kadıköy, İstanbul" },
            new() { FirstName = "Ayşe", LastName = "Demir", IdentityNumber = "23456789012", Phone = "0533 222 33 44", Email = "ayse@example.com", DriverLicenseNumber = "B-234567", DriverLicenseDate = new DateTime(2015, 9, 1), BirthDate = new DateTime(1992, 7, 21), Address = "Çankaya, Ankara" },
            new() { Type = CustomerType.Corporate, FirstName = "Mehmet", LastName = "Kaya", CompanyName = "Kaya Lojistik A.Ş.", TaxNumber = "1234567890", TaxOffice = "Kozyatağı", Phone = "0216 333 44 55", Email = "filo@kayalojistik.example", Address = "Ataşehir, İstanbul" },
            new() { FirstName = "Can", LastName = "Öztürk", IdentityNumber = "34567890123", Phone = "0544 555 66 77", IsBlacklisted = true, Notes = "Önceki kiralamada ödenmemiş hasar bedeli." },
        };
        db.Customers.AddRange(customers);
        db.SaveChanges();

        var now = DateTime.Now;
        var month = $"R360-{now:yyyyMM}-";
        var rentals = new List<Rental>
        {
            // Aktif kiralama
            new() { ContractNumber = month + "0001", Vehicle = vehicles[1], Customer = customers[0], Status = RentalStatus.Active, StartDate = today.AddDays(-2).AddHours(10), EndDate = today.AddDays(3).AddHours(10), PickupLocation = "İstanbul Havalimanı", ReturnLocation = "İstanbul Havalimanı", PickupMileage = 15200, PickupFuel = FuelLevel.Full, DailyRate = 1300, Days = 5, Deposit = 5000, TotalAmount = 6500 },
            // Gecikmiş iade
            new() { ContractNumber = month + "0002", Vehicle = vehicles[3], Customer = customers[2], Status = RentalStatus.Active, StartDate = today.AddDays(-6).AddHours(9), EndDate = today.AddDays(-1).AddHours(9), PickupLocation = "Merkez Ofis", ReturnLocation = "Merkez Ofis", PickupMileage = 61000, PickupFuel = FuelLevel.Full, DailyRate = 2800, Days = 5, Deposit = 10000, TotalAmount = 14000 },
            // Bugün başlayacak rezervasyon
            new() { ContractNumber = month + "0003", Vehicle = vehicles[2], Customer = customers[1], Status = RentalStatus.Reserved, StartDate = today.AddHours(14), EndDate = today.AddDays(4).AddHours(14), PickupLocation = "Merkez Ofis", ReturnLocation = "Sabiha Gökçen", DailyRate = 1900, Days = 4, Deposit = 7500, TotalAmount = 7600 },
            // Tamamlanmış kiralama
            new() { ContractNumber = month + "0004", Vehicle = vehicles[0], Customer = customers[1], Status = RentalStatus.Completed, StartDate = today.AddDays(-12).AddHours(11), EndDate = today.AddDays(-9).AddHours(11), ActualReturnDate = today.AddDays(-9).AddHours(10), PickupLocation = "Merkez Ofis", ReturnLocation = "Merkez Ofis", PickupMileage = 27900, ReturnMileage = 28500, PickupFuel = FuelLevel.Full, ReturnFuel = FuelLevel.ThreeQuarters, DailyRate = 1200, Days = 3, ExtraCharges = 400, Deposit = 5000, TotalAmount = 4000, ReturnNotes = "Yakıt farkı 400 ₺ ek ücret." },
        };
        vehicles[1].Status = VehicleStatus.Rented;
        vehicles[3].Status = VehicleStatus.Rented;
        db.Rentals.AddRange(rentals);
        db.SaveChanges();

        db.Payments.AddRange(
            new Payment { RentalId = rentals[0].Id, Amount = 6500, Type = PaymentType.Rental, Method = PaymentMethod.CreditCard, Date = rentals[0].StartDate },
            new Payment { RentalId = rentals[0].Id, Amount = 5000, Type = PaymentType.Deposit, Method = PaymentMethod.CreditCard, Date = rentals[0].StartDate, Description = "Kredi kartı provizyonu" },
            new Payment { RentalId = rentals[1].Id, Amount = 7000, Type = PaymentType.Rental, Method = PaymentMethod.BankTransfer, Date = rentals[1].StartDate, Description = "Ön ödeme" },
            new Payment { RentalId = rentals[3].Id, Amount = 4000, Type = PaymentType.Rental, Method = PaymentMethod.Cash, Date = rentals[3].ActualReturnDate!.Value },
            new Payment { RentalId = rentals[3].Id, Amount = 5000, Type = PaymentType.Deposit, Method = PaymentMethod.CreditCard, Date = rentals[3].StartDate },
            new Payment { RentalId = rentals[3].Id, Amount = 5000, Type = PaymentType.DepositRefund, Method = PaymentMethod.CreditCard, Date = rentals[3].ActualReturnDate!.Value }
        );
        db.MaintenanceRecords.AddRange(
            new MaintenanceRecord { Vehicle = vehicles[4], Date = today.AddDays(-1), Description = "Periyodik bakım + ön balata değişimi", Mileage = 33400, Cost = 6500 },
            new MaintenanceRecord { Vehicle = vehicles[0], Date = today.AddMonths(-2), Description = "Yağ ve filtre değişimi", Mileage = 25000, Cost = 2800 }
        );
        db.SaveChanges();
    }
}
