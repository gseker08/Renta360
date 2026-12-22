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
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName != nameof(NewRentalViewModel.SelectedVehicle) || vm.SelectedVehicle is null) return;
            Car.DriveIn();
            Lane.Roll();
        };
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (_loaded) return;
        _loaded = true;
        await _vm.LoadCustomersAsync();
    }

    // Android geri tuşu da başlıktaki geri düğmesi gibi önce bir önceki adıma döner.
    protected override bool OnBackButtonPressed()
    {
        _vm.BackCommand.Execute(null);
        return true;
    }

    private void OnPriceUnfocused(object? sender, FocusEventArgs e) => _vm.RefreshQuoteCommand.Execute(null);
}
