using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class LoginPage : ContentPage
{
    public LoginPage(LoginViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Car.DriveIn();
        Lane.Roll();
    }
}
