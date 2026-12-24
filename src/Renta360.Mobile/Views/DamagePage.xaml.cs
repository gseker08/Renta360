using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class DamagePage : ContentPage
{
    public DamagePage(DamageViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
