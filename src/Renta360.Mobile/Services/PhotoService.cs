namespace Renta360.Mobile.Services;

/// <summary>Kamerayla fotoğraf çekme ve (varsa) konum alma.</summary>
public class PhotoService
{
    public async Task<FileResult?> CaptureAsync()
    {
        if (!MediaPicker.Default.IsCaptureSupported)
        {
            // Emülatör/kamerasız cihaz: galeriden tek fotoğraf seç
            var picked = await MediaPicker.Default.PickPhotosAsync(new MediaPickerOptions { SelectionLimit = 1 });
            return picked.FirstOrDefault();
        }
        var status = await Permissions.RequestAsync<Permissions.Camera>();
        if (status != PermissionStatus.Granted)
            throw new ApiException("Fotoğraf çekmek için kamera izni gerekli.");
        return await MediaPicker.Default.CapturePhotoAsync();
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
