using Renta360.Mobile.Services;
using Renta360.Mobile.Views;

namespace Renta360.Mobile;

public partial class AppShell : Shell
{
    private readonly AuthService _auth;
    private readonly BiometricService _biometric;

    public AppShell(AuthService auth, BiometricService biometric)
    {
        InitializeComponent();
        _auth = auth;
        _biometric = biometric;

        Routing.RegisterRoute("newrental", typeof(NewRentalPage));
        Routing.RegisterRoute("rental", typeof(RentalDetailPage));
        Routing.RegisterRoute("delivery", typeof(DeliveryPage));
        Routing.RegisterRoute("return", typeof(ReturnPage));
        Routing.RegisterRoute("payment", typeof(PaymentPage));
        Routing.RegisterRoute("vehicle", typeof(VehicleDetailPage));
        Routing.RegisterRoute("vehicleedit", typeof(VehicleEditPage));
        Routing.RegisterRoute("customer", typeof(CustomerDetailPage));
        Routing.RegisterRoute("customeredit", typeof(CustomerEditPage));
        Routing.RegisterRoute("settings", typeof(SettingsPage));
        Routing.RegisterRoute("changepassword", typeof(ChangePasswordPage));
        Routing.RegisterRoute("users", typeof(UsersPage));
        Routing.RegisterRoute("useredit", typeof(UserEditPage));
        Routing.RegisterRoute("damage", typeof(DamagePage));
        Routing.RegisterRoute("rentaledit", typeof(RentalEditPage));
        Routing.RegisterRoute("extend", typeof(ExtendPage));
        Routing.RegisterRoute("company", typeof(CompanyPage));
        Routing.RegisterRoute("vehicledamages", typeof(VehicleDamagesPage));
        Routing.RegisterRoute("kabis", typeof(KabisPage));
        Routing.RegisterRoute("notifications", typeof(NotificationsPage));
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (await _auth.RestoreAsync())
            await GoToAsync(_biometric.IsEnabled ? "//unlock" : "//main/today");
    }
}
