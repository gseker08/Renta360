namespace Renta360.Mobile.Services;

/// <summary>Kamerayla fotoğraf çekme ve (varsa) konum alma.</summary>
public class PhotoService
{
    // Fotoğraf dik kaydedilir ve küçültülür: hasar işareti her ekranda aynı yere düşer, yükleme hızlanır.
    // Konum fotoğraf dosyasında değil, kayıtta tutulur.
    private static MediaPickerOptions Options => new()
    {
        SelectionLimit = 1, RotateImage = true, PreserveMetaData = false, MaximumWidth = 1920, MaximumHeight = 1920, CompressionQuality = 85,
    };

    public async Task<FileResult?> CaptureAsync()
    {
        if (!MediaPicker.Default.IsCaptureSupported)
        {
            // Emülatör/kamerasız cihaz: galeriden tek fotoğraf seç
            var picked = await MediaPicker.Default.PickPhotosAsync(Options);
            return picked.FirstOrDefault();
        }
        var status = await Permissions.RequestAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted)
            throw new ApiException("Fotoğraf çekmek için kamera izni gerekli.");
        return await MediaPicker.Default.CapturePhotoAsync(Options);
    }

    public async Task<Location?> TryGetLocationAsync()
    {
        try
        {
            var status = await Permissions.RequestAsync<Permissions.LocationWhenInUse>();
            if (status != PermissionStatus.Granted) return null;
            return await Geolocation.Default.GetLastKnownLocationAsync()
                   ?? await Geolocation.Default.GetLocationAsync(new GeolocationRequest(GeolocationAccuracy.Medium, TimeSpan.FromSeconds(5)));
        }
        catch
        {
            return null; // Konum isteğe bağlı; teslimi engellemez.
        }
    }
}
