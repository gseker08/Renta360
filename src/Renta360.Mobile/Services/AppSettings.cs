namespace Renta360.Mobile.Services;

/// <summary>Cihazda saklanan uygulama ayarları.</summary>
public class AppSettings
{
    private const string ApiUrlKey = "api_base_url";

    /// <summary>Android emülatöründen bilgisayardaki API: 10.0.2.2. Gerçek cihazda sunucu adresini Ayarlar'dan girin.</summary>
    public static string DefaultApiUrl =>
        DeviceInfo.Platform == DevicePlatform.Android ? "http://10.0.2.2:5259" : "http://localhost:5259";

    public string ApiBaseUrl
    {
        get => Preferences.Default.Get(ApiUrlKey, DefaultApiUrl);
        set => Preferences.Default.Set(ApiUrlKey, value.TrimEnd('/'));
    }

    public string AbsoluteUrl(string relative) =>
        relative.StartsWith("http", StringComparison.OrdinalIgnoreCase) ? relative : ApiBaseUrl + relative;
}
