using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class ExtendPage : ContentPage
{
    public ExtendPage(ExtendViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
