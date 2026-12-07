using System.Globalization;
using Renta360.Mobile.Services;

namespace Renta360.Mobile;

public partial class App : Application
{
    public static readonly CultureInfo Turkish = new("tr-TR");

    private readonly IServiceProvider _services;

    public App(IServiceProvider services, ApiClient api)
    {
        CultureInfo.DefaultThreadCurrentCulture = Turkish;
        CultureInfo.DefaultThreadCurrentUICulture = Turkish;
        CultureInfo.CurrentCulture = Turkish;
        CultureInfo.CurrentUICulture = Turkish;

        _services = services;
        InitializeComponent();

        // Oturum süresi dolunca giriş ekranına dön.
        api.Unauthorized += (_, _) => MainThread.BeginInvokeOnMainThread(async () => await Shell.Current.GoToAsync("//login"));
    }

    // Shell, App.xaml kaynakları (renkler, stiller) yüklendikten sonra oluşturulmalı;
    // constructor'a enjekte edilirse StaticResource bulunamaz ve uygulama açılışta çöker.
    protected override Window CreateWindow(IActivationState? activationState) =>
        new(_services.GetRequiredService<AppShell>());
}
