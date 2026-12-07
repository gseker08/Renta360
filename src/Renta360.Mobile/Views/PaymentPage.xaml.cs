using Renta360.Mobile.ViewModels;

namespace Renta360.Mobile.Views;

public partial class PaymentPage : ContentPage
{
    public PaymentPage(PaymentViewModel vm)
    {
        InitializeComponent();
        BindingContext = vm;
    }
}
