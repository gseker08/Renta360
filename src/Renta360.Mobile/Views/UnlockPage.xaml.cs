using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class UnlockPage : ContentPage
{
    private readonly UnlockViewModel _vm;
    private bool _asked;

    public UnlockPage(UnlockViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        // Açılışta bir kez kendiliğinden sorulur; vazgeçilirse düğmeyle yeniden denenir.
        if (_asked) return;
        _asked = true;
        await _vm.UnlockAsync();
    }
}
