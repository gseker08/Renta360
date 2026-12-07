using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class CustomerEditPage : ContentPage
{
    public CustomerEditPage(CustomerEditViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
