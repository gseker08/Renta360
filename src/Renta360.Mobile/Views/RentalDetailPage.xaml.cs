using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class RentalDetailPage : ContentPage
{
    public RentalDetailPage(RentalDetailViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
