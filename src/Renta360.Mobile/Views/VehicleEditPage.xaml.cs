using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class VehicleEditPage : ContentPage
{
    public VehicleEditPage(VehicleEditViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
