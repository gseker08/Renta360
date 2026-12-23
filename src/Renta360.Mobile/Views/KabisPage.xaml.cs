using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class KabisPage : ContentPage
{
    private readonly KabisViewModel _vm;

    public KabisPage(KabisViewModel vm)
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
