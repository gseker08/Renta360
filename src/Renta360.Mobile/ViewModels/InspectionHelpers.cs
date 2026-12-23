using Renta360.Contracts;
using Renta360.Mobile.Services;

namespace Renta360.Mobile.ViewModels;

internal static class InspectionHelpers
{
    /// <summary>Kamerayla çeker, konumu ekler ve yükler. İptal edilirse null döner.</summary>
    public static async Task<PhotoDto?> CaptureAndUploadAsync(ApiClient api, PhotoService photos, int rentalId,
        InspectionStage stage, PhotoSlot slot)
    {
        var file = await photos.CaptureAsync();
        if (file is null) return null;
        slot.IsUploading = true;
        try
        {
            var location = await photos.TryGetLocationAsync();
            await using var stream = await file.OpenReadAsync();
            var contentType = string.IsNullOrWhiteSpace(file.ContentType) ? "image/jpeg" : file.ContentType;
            var photo = await api.UploadPhotoAsync(rentalId, stage, slot.Angle, stream, contentType, DateTime.Now, location);
            slot.PhotoUrl = api.AbsoluteUrl(photo.Url);
            slot.TakenAt = photo.TakenAt;
            slot.IsNoDifference = false;
            return photo;
        }
        finally
        {
            slot.IsUploading = false;
        }
    }

    public static void MarkNext(IEnumerable<PhotoSlot> slots)
    {
        var next = slots.FirstOrDefault(s => s.IsMissing);
        foreach (var s in slots) s.IsNext = ReferenceEquals(s, next);
    }

    public static readonly IReadOnlyList<FuelLevel> FuelLevels = Enum.GetValues<FuelLevel>();
    public static readonly IReadOnlyList<DamageSeverity> Severities = Enum.GetValues<DamageSeverity>();
}
