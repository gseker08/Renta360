using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class UserEditPage : ContentPage
{
    public UserEditPage(UserEditViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
