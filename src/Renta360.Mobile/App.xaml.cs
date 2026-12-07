using System.Globalization;
using Renta360.Mobile.Services;

namespace Renta360.Mobile;

public partial class App : Application
{
    public static readonly CultureInfo Turkish = new("tr-TR");

    public App(AppShell shell, ApiClient api)
    {
        CultureInfo.DefaultThreadCurrentCulture = Turkish;
        CultureInfo.DefaultThreadCurrentUICulture = Turkish;
        CultureInfo.CurrentCulture = Turkish;
        CultureInfo.CurrentUICulture = Turkish;

        InitializeComponent();
        MainPage = shell;

        // Oturum süresi dolunca giriş ekranına dön.
        api.Unauthorized += (_, _) => MainThread.BeginInvokeOnMainThread(async () => await Shell.Current.GoToAsync("//login"));
    }
}
