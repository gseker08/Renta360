using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class CustomersPage : ContentPage
{
    private readonly CustomersViewModel _vm;

    public CustomersPage(CustomersViewModel vm)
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
