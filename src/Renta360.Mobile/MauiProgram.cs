using CommunityToolkit.Maui;
using Microsoft.Extensions.Logging;
using Plugin.Maui.Biometric;
using Renta360.Mobile.Controls;
using Renta360.Mobile.Services;
using Renta360.Mobile.ViewModels;
using Renta360.Mobile.Views;

namespace Renta360.Mobile;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseMauiCommunityToolkit()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("Archivo-Regular.ttf", "ArchivoRegular");
                fonts.AddFont("Archivo-SemiBold.ttf", "ArchivoSemiBold");
                fonts.AddFont("Archivo-Bold.ttf", "ArchivoBold");
                fonts.AddFont("Archivo-Wide.ttf", "ArchivoWide");
                fonts.AddFont("Archivo-WideBlack.ttf", "ArchivoWideBlack");
                fonts.AddFont("Archivo-Plate.ttf", "ArchivoPlate");
            });
        NativeStyling.Apply();

        // Servisler
        builder.Services.AddSingleton<AppSettings>();
        builder.Services.AddSingleton<AuthService>();
        builder.Services.AddSingleton<IDialogService, DialogService>();
        builder.Services.AddSingleton<PhotoService>();
        builder.Services.AddSingleton<IBiometric>(BiometricAuthenticationService.Default);
        builder.Services.AddSingleton<BiometricService>();
        builder.Services.AddSingleton(sp => new ApiClient(new HttpClient(), sp.GetRequiredService<AppSettings>(), sp.GetRequiredService<AuthService>()));
        builder.Services.AddSingleton<AppShell>();

        // Sekme sayfaları (tekil) ve detay sayfaları (her açılışta yeni)
        builder.Services.AddSingleton<LoginPage>().AddSingleton<LoginViewModel>();
        builder.Services.AddSingleton<TodayPage>().AddSingleton<TodayViewModel>();
        builder.Services.AddSingleton<RentalsPage>().AddSingleton<RentalsViewModel>();
        builder.Services.AddSingleton<VehiclesPage>().AddSingleton<VehiclesViewModel>();
        builder.Services.AddSingleton<CustomersPage>().AddSingleton<CustomersViewModel>();

        builder.Services.AddTransient<NewRentalPage>().AddTransient<NewRentalViewModel>();
        builder.Services.AddTransient<RentalDetailPage>().AddTransient<RentalDetailViewModel>();
        builder.Services.AddTransient<DeliveryPage>().AddTransient<DeliveryViewModel>();
        builder.Services.AddTransient<ReturnPage>().AddTransient<ReturnViewModel>();
        builder.Services.AddTransient<PaymentPage>().AddTransient<PaymentViewModel>();
        builder.Services.AddTransient<VehicleDetailPage>().AddTransient<VehicleDetailViewModel>();
        builder.Services.AddTransient<VehicleEditPage>().AddTransient<VehicleEditViewModel>();
        builder.Services.AddTransient<CustomerDetailPage>().AddTransient<CustomerDetailViewModel>();
        builder.Services.AddTransient<CustomerEditPage>().AddTransient<CustomerEditViewModel>();
        builder.Services.AddTransient<SettingsPage>().AddTransient<SettingsViewModel>();
        builder.Services.AddTransient<ChangePasswordPage>().AddTransient<ChangePasswordViewModel>();
        builder.Services.AddTransient<UsersPage>().AddTransient<UsersViewModel>();
        builder.Services.AddTransient<UserEditPage>().AddTransient<UserEditViewModel>();
        builder.Services.AddTransient<DamagePage>().AddTransient<DamageViewModel>();
        builder.Services.AddTransient<RentalEditPage>().AddTransient<RentalEditViewModel>();
        builder.Services.AddTransient<ExtendPage>().AddTransient<ExtendViewModel>();
        builder.Services.AddTransient<CompanyPage>().AddTransient<CompanyViewModel>();
        builder.Services.AddTransient<VehicleDamagesPage>().AddTransient<VehicleDamagesViewModel>();
        builder.Services.AddTransient<KabisPage>().AddTransient<KabisViewModel>();
        builder.Services.AddTransient<NotificationsPage>().AddTransient<NotificationsViewModel>();
        builder.Services.AddTransient<UnlockPage>().AddTransient<UnlockViewModel>();

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
