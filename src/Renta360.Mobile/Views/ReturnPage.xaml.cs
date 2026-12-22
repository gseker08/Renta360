using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class ReturnPage : ContentPage
{
    private readonly ReturnViewModel _vm;

    public ReturnPage(ReturnViewModel vm)
    {
        InitializeComponent();
        BindingContext = _vm = vm;
    }

    protected override bool OnBackButtonPressed()
    {
        _vm.BackCommand.Execute(null);
        return true;
    }
}
