using System.ComponentModel.DataAnnotations;

namespace Renta360.Contracts;

public enum VehicleStatus
{
    [Display(Name = "Müsait")] Available = 1,
    [Display(Name = "Kirada")] Rented = 2,
    [Display(Name = "Bakımda")] Maintenance = 4,
    [Display(Name = "Hizmet Dışı")] OutOfService = 5
}

public enum FuelType
{
    [Display(Name = "Benzin")] Gasoline = 1,
    [Display(Name = "Dizel")] Diesel = 2,
    [Display(Name = "LPG")] Lpg = 3,
    [Display(Name = "Hibrit")] Hybrid = 4,
    [Display(Name = "Elektrik")] Electric = 5
}

public enum TransmissionType
{
    [Display(Name = "Manuel")] Manual = 1,
    [Display(Name = "Otomatik")] Automatic = 2
}

public enum VehicleCategory
{
    [Display(Name = "Ekonomik")] Economy = 1,
    [Display(Name = "Orta Sınıf")] Compact = 2,
    [Display(Name = "Üst Sınıf")] Premium = 3,
    [Display(Name = "SUV")] Suv = 4,
    [Display(Name = "Ticari / Van")] Van = 5
}

public enum CustomerType
{
    [Display(Name = "Bireysel")] Individual = 1,
    [Display(Name = "Kurumsal")] Corporate = 2
}

public enum RentalStatus
{
    [Display(Name = "Rezervasyon")] Reserved = 1,
    [Display(Name = "Aktif (Kirada)")] Active = 2,
    [Display(Name = "Tamamlandı")] Completed = 3,
    [Display(Name = "İptal")] Cancelled = 4
}

public enum PaymentMethod
{
    [Display(Name = "Nakit")] Cash = 1,
    [Display(Name = "Kredi Kartı")] CreditCard = 2,
    [Display(Name = "Havale / EFT")] BankTransfer = 3
}

public enum PaymentType
{
    [Display(Name = "Kira Ödemesi")] Rental = 1,
    [Display(Name = "Depozito")] Deposit = 2,
    [Display(Name = "Depozito İadesi")] DepositRefund = 3,
    [Display(Name = "Ek Ücret")] ExtraCharge = 4
}

public enum FuelLevel
{
    [Display(Name = "Boş")] Empty = 0,
    [Display(Name = "1/4")] Quarter = 1,
    [Display(Name = "1/2")] Half = 2,
    [Display(Name = "3/4")] ThreeQuarters = 3,
    [Display(Name = "Dolu")] Full = 4
}
