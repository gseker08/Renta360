using Renta360.Mobile.Services;
using Renta360.Mobile.Views;

namespace Renta360.Mobile;

public partial class AppShell : Shell
{
    private readonly AuthService _auth;

    public AppShell(AuthService auth)
    {
        InitializeComponent();
        _auth = auth;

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
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (await _auth.RestoreAsync())
            await GoToAsync("//main/today");
    }
}
