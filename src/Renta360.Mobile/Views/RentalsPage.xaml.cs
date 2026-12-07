using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class RentalsPage : ContentPage
{
    private readonly RentalsViewModel _vm;

    public RentalsPage(RentalsViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_vm.CanCreateRental) ToolbarItems.Clear();
        await _vm.LoadAsync();
    }
}
