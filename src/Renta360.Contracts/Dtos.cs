namespace Renta360.Contracts;

// ---- Kimlik doğrulama ----
public record LoginRequest(string Email, string Password);
public record UserDto(int Id, string FullName, string Email, UserRole Role);
public record LoginResponse(string Token, DateTime ExpiresAt, UserDto User, string? RefreshToken = null, DateTime? RefreshExpiresAt = null);
public record RefreshRequest(string RefreshToken);

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

// ---- Kullanıcı yönetimi (yalnızca yönetici) ----
public record UserListItemDto(int Id, string FullName, string Email, UserRole Role, bool IsActive, DateTime CreatedAt);
public record CreateUserRequest(string FullName, string Email, UserRole Role, string Password);
public record UpdateUserRequest(string FullName, string Email, UserRole Role, bool IsActive);
public record ResetPasswordRequest(string NewPassword);

// ---- Ortak ----
public record ApiError(string Message, IReadOnlyList<string> Errors);
public record PagedResult<T>(IReadOnlyList<T> Items, int Total);

// ---- Araç ----
public record VehicleDto(
    int Id, string Plate, string Brand, string Model, int Year, string? Color,
    VehicleCategory Category, FuelType FuelType, TransmissionType Transmission,
    int Mileage, decimal DailyRate, VehicleStatus Status, string? ChassisNumber,
    DateTime? InsuranceExpiry, DateTime? CascoExpiry, DateTime? InspectionExpiry, string? Notes)
{
    public string DisplayName => $"{Plate} · {Brand} {Model}";
}

public class VehicleUpsertRequest
{
    public string Plate { get; set; } = "";
    public string Brand { get; set; } = "";
    public string Model { get; set; } = "";
    public int Year { get; set; } = DateTime.Today.Year;
    public string? Color { get; set; }
    public VehicleCategory Category { get; set; } = VehicleCategory.Economy;
    public FuelType FuelType { get; set; } = FuelType.Gasoline;
    public TransmissionType Transmission { get; set; } = TransmissionType.Manual;
    public int Mileage { get; set; }
    public decimal DailyRate { get; set; }
    public VehicleStatus Status { get; set; } = VehicleStatus.Available;
    public string? ChassisNumber { get; set; }
    public DateTime? InsuranceExpiry { get; set; }
    public DateTime? CascoExpiry { get; set; }
    public DateTime? InspectionExpiry { get; set; }
    public string? Notes { get; set; }
}

public record MaintenanceDto(int Id, DateTime Date, string Description, int? Mileage, decimal Cost);
public record AddMaintenanceRequest(DateTime Date, string Description, int? Mileage, decimal Cost);

public record VehicleDetailDto(
    VehicleDto Vehicle,
    IReadOnlyList<RentalSummaryDto> Rentals,
    IReadOnlyList<MaintenanceDto> Maintenance,
    IReadOnlyList<DamageDto> OpenDamages,
    IReadOnlyList<DamageDto> RepairedDamages);

// ---- Müşteri ----
public record CustomerDto(
    int Id, CustomerType Type, string FirstName, string LastName, string? CompanyName,
    string? IdentityNumber, string? TaxNumber, string? TaxOffice, string Phone, string? Email,
    string? Address, DateTime? BirthDate, string? DriverLicenseNumber, DateTime? DriverLicenseDate,
    bool IsBlacklisted, string? Notes)
{
    public string FullName => Type == CustomerType.Corporate && !string.IsNullOrWhiteSpace(CompanyName)
        ? $"{CompanyName} ({FirstName} {LastName})"
        : $"{FirstName} {LastName}";
}

public class CustomerUpsertRequest
{
    public CustomerType Type { get; set; } = CustomerType.Individual;
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string? CompanyName { get; set; }
    public string? IdentityNumber { get; set; }
    public string? TaxNumber { get; set; }
    public string? TaxOffice { get; set; }
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string? Address { get; set; }
    public DateTime? BirthDate { get; set; }
    public string? DriverLicenseNumber { get; set; }
    public DateTime? DriverLicenseDate { get; set; }
    public bool IsBlacklisted { get; set; }
    public string? Notes { get; set; }
}

public enum RiskLevel { Low = 1, Medium = 2, High = 3 }

public record CustomerRiskDto(int Score, RiskLevel Level, int RentalCount, int LateReturns, int Damages, decimal OpenBalance);

public record CustomerDetailDto(
    CustomerDto Customer,
    CustomerRiskDto Risk,
    decimal TotalPaid,
    IReadOnlyList<RentalSummaryDto> Rentals);

// ---- Kiralama ----
public record RentalSummaryDto(
    int Id, string ContractNumber, RentalStatus Status,
    DateTime StartDate, DateTime EndDate, DateTime? ActualReturnDate,
    int VehicleId, string Plate, string VehicleName,
    int CustomerId, string CustomerName, string CustomerPhone,
    string? PickupLocation, string? ReturnLocation,
    decimal TotalAmount, decimal Balance, bool IsOverdue,
    VehicleCategory VehicleCategory = VehicleCategory.Compact, string? VehicleColor = null);

public record PaymentDto(int Id, DateTime Date, decimal Amount, PaymentMethod Method, PaymentType Type, string? Description,
    DateTime? VoidedAt = null, string? VoidReason = null);
public record VoidPaymentRequest(string Reason);

/// <summary>İadede eklenen ücret kalemi.</summary>
public record ChargeDto(ChargeType Type, decimal Amount, string? Description);

public record ExtensionDto(int Id, DateTime PreviousEndDate, DateTime NewEndDate, decimal AddedAmount, DateTime CreatedAt, string? CreatedBy);

/// <summary>Kimlik veya ehliyet fotoğrafı. Bağlantı 10 dakika geçerlidir.</summary>
public record RentalDocumentDto(int Id, DocumentType Type, DateTime TakenAt, string Url);

public record PhotoDto(int Id, InspectionStage Stage, PhotoAngle Angle, DateTime TakenAt, double? Latitude, double? Longitude, string Url,
    DateTime? NoDifferenceAt = null);

public record DamageDto(int Id, int? RentalId, PhotoAngle Angle, string Description, DamageSeverity Severity,
    InspectionStage DetectedAt, int? PhotoId, DateTime CreatedAt,
    double? MarkX = null, double? MarkY = null, string? PhotoUrl = null, DateTime? RepairedAt = null);

public record RentalDetailDto(
    RentalSummaryDto Summary,
    VehicleDto Vehicle,
    CustomerDto Customer,
    int? PickupMileage, int? ReturnMileage, FuelLevel? PickupFuel, FuelLevel? ReturnFuel,
    decimal DailyRate, int Days, decimal Discount, decimal ExtraCharges, decimal Deposit,
    decimal PaidAmount, decimal DepositHeld,
    string? Notes, string? ReturnNotes,
    bool HasSignature, DateTime? SignedAt,
    bool KabisPickupReported, bool KabisReturnReported,
    IReadOnlyList<PaymentDto> Payments,
    IReadOnlyList<PhotoDto> Photos,
    IReadOnlyList<DamageDto> Damages,
    IReadOnlyList<PhotoAngle> MissingPickupAngles,
    IReadOnlyList<PhotoAngle> MissingReturnAngles,
    IReadOnlyList<ChargeDto> Charges,
    IReadOnlyList<ExtensionDto> Extensions,
    IReadOnlyList<RentalDocumentDto> Documents,
    DateTime? DocumentsCheckedAt, string? DocumentsCheckedBy);

/// <summary>Rezervasyon düzenleme. Müşteri değiştirilemez.</summary>
public class UpdateRentalRequest
{
    public int VehicleId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? PickupLocation { get; set; }
    public string? ReturnLocation { get; set; }
    public decimal DailyRate { get; set; }
    public decimal Discount { get; set; }
    public decimal Deposit { get; set; }
    public string? Notes { get; set; }
}

public record ExtendRentalRequest(DateTime NewEndDate);

/// <summary>Uzatma önizlemesi. Araç doluysa <see cref="Error"/> nedenini söyler.</summary>
public record ExtensionQuoteDto(bool IsAvailable, string? Error, DateTime? NextReservationStart,
    int Days, int AddedDays, decimal AddedAmount, decimal NewTotal);

public class CreateRentalRequest
{
    public int CustomerId { get; set; }
    public int VehicleId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string? PickupLocation { get; set; }
    public string? ReturnLocation { get; set; }
    public decimal? DailyRate { get; set; }
    public decimal Discount { get; set; }
    public decimal Deposit { get; set; }
    public string? Notes { get; set; }
}

public record PriceQuoteDto(int Days, decimal DailyRate, decimal Subtotal, decimal Discount, decimal Total);

public record DeliverRequest(int PickupMileage, FuelLevel PickupFuel, bool KabisReported, bool DocumentsChecked = false);

public record ReturnRequest(DateTime ReturnDate, int ReturnMileage, FuelLevel ReturnFuel, decimal ExtraCharges, string? ReturnNotes, bool KabisReported,
    IReadOnlyList<ChargeDto>? Charges = null, SettlementRequest? Settlement = null);

/// <summary>
/// İadede hesabın kapatılması. <see cref="DepositOffset"/> tutulan depozitodan borca sayılan,
/// <see cref="Payment"/> tahsil edilen, <see cref="DepositRefund"/> müşteriye geri verilen tutardır.
/// </summary>
public record SettlementRequest(decimal DepositOffset, decimal Payment, PaymentMethod PaymentMethod,
    decimal DepositRefund, PaymentMethod RefundMethod);

/// <summary>İade tamamlanmadan önce gösterilecek hesap.</summary>
public record ReturnQuoteDto(int Days, decimal RentAmount, decimal Discount, decimal ExtraCharges, decimal Total,
    decimal PaidAmount, decimal Balance, decimal DepositHeld);

public record AddPaymentRequest(decimal Amount, PaymentMethod Method, PaymentType Type, string? Description);

public record AddDamageRequest(InspectionStage Stage, PhotoAngle Angle, string Description, DamageSeverity Severity, int? PhotoId,
    double? MarkX = null, double? MarkY = null);

/// <summary>Bir açı için teslim ve iade fotoğrafı ile o açıdaki hasarlar.</summary>
public record ComparisonItemDto(PhotoAngle Angle, PhotoDto? PickupPhoto, PhotoDto? ReturnPhoto, IReadOnlyList<DamageDto> Damages);

// ---- İşletme ayarları ----
public class CompanySettingsDto
{
    public string Name { get; set; } = "";
    public string? Address { get; set; }
    public string? Phone { get; set; }
    public string? TaxOffice { get; set; }
    public string? TaxNumber { get; set; }
    public List<string> Terms { get; set; } = new();
    public int AlertDays { get; set; } = 30;
    public bool RequireDocumentPhotos { get; set; } = true;
}

// ---- Pano ----
/// <summary>Yapılmamış KABİS bildirimi.</summary>
public record KabisReminderDto(int RentalId, string Plate, string CustomerName, InspectionStage Stage, DateTime EventDate);

public record ExpiryAlertDto(int VehicleId, string Plate, string VehicleName, string Kind, DateTime Date, int DaysLeft);

public record DashboardDto(
    int TotalVehicles, int AvailableVehicles, int RentedVehicles, int MaintenanceVehicles,
    int ActiveRentals, int OccupancyPercent, decimal MonthRevenue, decimal OutstandingBalance,
    IReadOnlyList<RentalSummaryDto> TodayPickups,
    IReadOnlyList<RentalSummaryDto> TodayReturns,
    IReadOnlyList<RentalSummaryDto> OverdueRentals,
    IReadOnlyList<ExpiryAlertDto> ExpiryAlerts,
    IReadOnlyList<KabisReminderDto> KabisReminders);
