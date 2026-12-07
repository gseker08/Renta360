using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class VehiclesPage : ContentPage
{
    private readonly VehiclesViewModel _vm;

    public VehiclesPage(VehiclesViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (!_vm.CanEdit) ToolbarItems.Clear();
        await _vm.LoadAsync();
    }
}
