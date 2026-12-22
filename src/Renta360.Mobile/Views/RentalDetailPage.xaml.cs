using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class RentalDetailPage : ContentPage
{
    private bool _shown;

    public RentalDetailPage(RentalDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(RentalDetailViewModel.Detail) || _shown) return;
            _shown = true;
            Car.DriveIn();
        };
    }
}
