using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class CompanyPage : ContentPage
{
    private readonly CompanyViewModel _vm;

    public CompanyPage(CompanyViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.LoadAsync();
    }
}
