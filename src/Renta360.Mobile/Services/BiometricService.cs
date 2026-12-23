using Plugin.Maui.Biometric;

namespace Renta360.Mobile.Services;

/// <summary>Açık oturumun kilidini parmak izi veya yüzle açar. Tercih bu cihazda saklanır.</summary>
public class BiometricService
{
    private const string EnabledKey = "biometric_lock";
    private readonly IBiometric _biometric;

    public BiometricService(IBiometric biometric) => _biometric = biometric;

    public bool IsEnabled
    {
        get => Preferences.Default.Get(EnabledKey, false);
        set => Preferences.Default.Set(EnabledKey, value);
    }

    /// <summary>Doğrulama ister. Başarılıysa null, değilse kullanıcıya gösterilecek nedeni döner.</summary>
    public async Task<string?> UnlockAsync(string title)
    {
        // Eklenti Android 8 ve üstünü destekler.
        if (OperatingSystem.IsAndroid() && !OperatingSystem.IsAndroidVersionAtLeast(26)) return "Bu Android sürümünde desteklenmiyor.";
        try
        {
            var status = await _biometric.GetAuthenticationStatusAsync(AuthenticatorStrength.Weak);
            if (status is BiometricHwStatus.NotEnrolled or BiometricHwStatus.PresentButNotEnrolled)
                return "Telefonda kayıtlı parmak izi veya yüz yok. Önce telefonun ayarlarından ekleyin.";
            if (status != BiometricHwStatus.Success) return "Bu telefonda parmak izi veya yüz tanıma kullanılamıyor.";

            var result = await _biometric.AuthenticateAsync(new AuthenticationRequest
            {
                Title = title,
                Subtitle = "Renta360",
                NegativeText = "Vazgeç",
                AuthStrength = AuthenticatorStrength.Weak,
            }, CancellationToken.None);
            return result.Status == BiometricResponseStatus.Success ? null : "Doğrulanamadı. Tekrar deneyin.";
        }
        catch (Exception)
        {
            return "Parmak izi veya yüz tanıma şu anda kullanılamıyor.";
        }
    }
}
