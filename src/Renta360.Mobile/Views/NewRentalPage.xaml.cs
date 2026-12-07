using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class NewRentalPage : ContentPage
{
    private readonly NewRentalViewModel _vm;
    private bool _loaded;

    public NewRentalPage(NewRentalViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_loaded) return;
        _loaded = true;
        await _vm.LoadCustomersAsync();
    }

    private void OnPriceUnfocused(object? sender, FocusEventArgs e) => _vm.RefreshQuoteCommand.Execute(null);
}
