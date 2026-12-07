using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class ReturnPage : ContentPage
{
    public ReturnPage(ReturnViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
