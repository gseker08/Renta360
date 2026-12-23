using Renta360.Contracts;
using Renta360.Core.Domain;

namespace Renta360.Api.Infrastructure;

public static class Mapping
{
    public static VehicleDto ToDto(this Vehicle v) => new(
        v.Id, v.Plate, v.Brand, v.Model, v.Year, v.Color, v.Category, v.FuelType, v.Transmission,
        v.Mileage, v.DailyRate, v.Status, v.ChassisNumber, v.InsuranceExpiry, v.CascoExpiry, v.InspectionExpiry, v.Notes);

    public static void Apply(this Vehicle v, VehicleUpsertRequest r)
    {
        v.Plate = r.Plate; v.Brand = r.Brand.Trim(); v.Model = r.Model.Trim(); v.Year = r.Year; v.Color = r.Color;
        v.Category = r.Category; v.FuelType = r.FuelType; v.Transmission = r.Transmission; v.Mileage = r.Mileage;
        v.DailyRate = r.DailyRate; v.Status = r.Status; v.ChassisNumber = r.ChassisNumber;
        v.InsuranceExpiry = r.InsuranceExpiry; v.CascoExpiry = r.CascoExpiry; v.InspectionExpiry = r.InspectionExpiry; v.Notes = r.Notes;
    }

    public static CustomerDto ToDto(this Customer c) => new(
        c.Id, c.Type, c.FirstName, c.LastName, c.CompanyName, c.IdentityNumber, c.TaxNumber, c.TaxOffice,
        c.Phone, c.Email, c.Address, c.BirthDate, c.DriverLicenseNumber, c.DriverLicenseDate, c.IsBlacklisted, c.Notes);

    public static void Apply(this Customer c, CustomerUpsertRequest r)
    {
        c.Type = r.Type; c.FirstName = r.FirstName.Trim(); c.LastName = r.LastName.Trim(); c.CompanyName = r.CompanyName;
        c.IdentityNumber = string.IsNullOrWhiteSpace(r.IdentityNumber) ? null : r.IdentityNumber.Trim();
        c.TaxNumber = r.TaxNumber; c.TaxOffice = r.TaxOffice; c.Phone = r.Phone.Trim(); c.Email = r.Email;
        c.Address = r.Address; c.BirthDate = r.BirthDate; c.DriverLicenseNumber = r.DriverLicenseNumber;
        c.DriverLicenseDate = r.DriverLicenseDate; c.IsBlacklisted = r.IsBlacklisted; c.Notes = r.Notes;
    }

    /// <summary>Rental, Vehicle, Customer ve Payments yüklenmiş olmalı.</summary>
    public static RentalSummaryDto ToSummary(this Rental r) => new(
        r.Id, r.ContractNumber, r.Status, r.StartDate, r.EndDate, r.ActualReturnDate,
        r.VehicleId, r.Vehicle?.Plate ?? "", r.Vehicle is null ? "" : $"{r.Vehicle.Brand} {r.Vehicle.Model}",
        r.CustomerId, r.Customer?.FullName ?? "", r.Customer?.Phone ?? "",
        r.PickupLocation, r.ReturnLocation, r.TotalAmount, r.Balance, r.IsOverdue,
        r.Vehicle?.Category ?? VehicleCategory.Compact, r.Vehicle?.Color);

    public static PaymentDto ToDto(this Payment p) => new(p.Id, p.Date, p.Amount, p.Method, p.Type, p.Description, p.VoidedAt, p.VoidReason);

    public static DamageDto ToDto(this DamageRecord d, FileUrlSigner signer) => new(d.Id, d.RentalId, d.Angle, d.Description, d.Severity,
        d.DetectedAt, d.PhotoId, d.CreatedAt, d.MarkX, d.MarkY, d.PhotoId is { } photoId ? signer.PhotoUrl(photoId) : null, d.RepairedAt);

    public static MaintenanceDto ToDto(this MaintenanceRecord m) => new(m.Id, m.Date, m.Description, m.Mileage, m.Cost);

    public static PhotoDto ToDto(this RentalPhoto p, FileUrlSigner signer) =>
        new(p.Id, p.Stage, p.Angle, p.TakenAt, p.Latitude, p.Longitude, signer.PhotoUrl(p.Id), p.NoDifferenceAt);
}
