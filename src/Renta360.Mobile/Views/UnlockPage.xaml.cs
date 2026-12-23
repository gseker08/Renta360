using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class UnlockPage : ContentPage
{
    private readonly UnlockViewModel _vm;

    public UnlockPage(UnlockViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await _vm.UnlockAsync();
    }
}
