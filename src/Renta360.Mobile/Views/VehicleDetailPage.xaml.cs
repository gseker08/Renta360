using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class VehicleDetailPage : ContentPage
{
    private bool _shown;

    public VehicleDetailPage(VehicleDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(VehicleDetailViewModel.Detail) || _shown) return;
            _shown = true;
            Car.DriveIn();
            Lane.Roll();
        };
    }
}
