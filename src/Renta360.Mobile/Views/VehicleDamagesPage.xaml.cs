using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class VehicleDamagesPage : ContentPage
{
    public VehicleDamagesPage(VehicleDamagesViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
