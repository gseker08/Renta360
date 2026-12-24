using Android.App;
using Android.Content.PM;
using Android.OS;
using AndroidX.Core.View;

namespace Renta360.Mobile;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        // Bütün başlıklar mavi: durum çubuğu simgeleri açık renk kalsın.
        if (Window is not { } window || WindowCompat.GetInsetsController(window, window.DecorView) is not { } bars) return;
        bars.AppearanceLightStatusBars = false;
        // Alt sistem çubuğu beyaz alt panellerin devamı gibi görünsün. Android 15'ten itibaren zaten saydamdır.
        bars.AppearanceLightNavigationBars = true;
        if (!OperatingSystem.IsAndroidVersionAtLeast(35)) window.SetNavigationBarColor(Android.Graphics.Color.White);
    }
}
