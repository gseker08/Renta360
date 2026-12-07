using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class VehicleDetailPage : ContentPage
{
    public VehicleDetailPage(VehicleDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
        if (!vm.CanEdit) ToolbarItems.Clear();
    }
}
