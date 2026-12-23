using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class RentalEditPage : ContentPage
{
    private readonly RentalEditViewModel _vm;

    public RentalEditPage(RentalEditViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    private async void OnPriceUnfocused(object? sender, FocusEventArgs e) => await _vm.RefreshAsync();
}
